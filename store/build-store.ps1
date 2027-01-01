# Builds ControllerBattery-Store.msix: the exe plus the Store manifest and logos.
# Run build.cmd first. Needs the Windows SDK (makeappx.exe). The package is not signed:
# the Microsoft Store signs it after you upload it in Partner Center.
# Run: powershell -ExecutionPolicy Bypass -File store\build-store.ps1
param(
    [string]$Exe = (Join-Path $PSScriptRoot '..\ControllerBattery.exe'),
    [string]$Out = (Join-Path $PSScriptRoot '..\ControllerBattery-Store.msix')
)
$ErrorActionPreference = 'Stop'

function Find-MakeAppx {
    $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    $found = Get-ChildItem $kits -Recurse -Filter makeappx.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\' } | Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $found) { throw 'makeappx.exe not found. Install the Windows SDK (winget install Microsoft.WindowsSDK.10.0.26100).' }
    $found.FullName
}

$identity = @{}
Get-Content (Join-Path $PSScriptRoot 'identity.txt') | Where-Object { $_ -match '^\s*[A-Za-z]+=' } | ForEach-Object {
    $name, $value = $_ -split '=', 2
    $identity[$name.Trim()] = $value.Trim()
}
foreach ($key in 'Name', 'Publisher', 'PublisherDisplayName') {
    if (-not $identity[$key]) { throw "store\identity.txt has no $key" }
}
if ($identity['Name'] -like 'REPLACE-ME*') {
    Write-Warning 'store\identity.txt still has placeholder values. This package cannot be uploaded to the Store yet.'
}

$stage = Join-Path ([IO.Path]::GetTempPath()) ('cb-store-' + [Guid]::NewGuid().ToString('N'))
try {
    [void](New-Item -ItemType Directory $stage)
    Copy-Item $Exe (Join-Path $stage 'ControllerBattery.exe')
    Copy-Item (Join-Path $PSScriptRoot 'Assets') (Join-Path $stage 'Assets') -Recurse

    $manifest = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'AppxManifest.xml'))
    $manifest = $manifest.Replace('@IDENTITY_NAME@', [Security.SecurityElement]::Escape($identity['Name']))
    $manifest = $manifest.Replace('@PUBLISHER@', [Security.SecurityElement]::Escape($identity['Publisher']))
    $manifest = $manifest.Replace('@PUBLISHER_DISPLAY_NAME@', [Security.SecurityElement]::Escape($identity['PublisherDisplayName']))
    [IO.File]::WriteAllText((Join-Path $stage 'AppxManifest.xml'), $manifest, (New-Object Text.UTF8Encoding($false)))

    & (Find-MakeAppx) pack /d $stage /p $Out /o
    if ($LASTEXITCODE -ne 0) { throw "makeappx failed with code $LASTEXITCODE" }
    "Built $Out"
}
finally {
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
}
