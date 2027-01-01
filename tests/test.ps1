# Checks the decoding and saved data inside ControllerBattery.exe. Needs no controller.
# Run: powershell -ExecutionPolicy Bypass -File tests\test.ps1
param([string]$Exe = (Join-Path $PSScriptRoot '..\ControllerBattery.exe'))
$ErrorActionPreference = 'Stop'
$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($exe))
$script:failed = 0

function Check($name, $actual, $expected) {
    if ("$actual" -ceq "$expected") { "PASS $name -> $actual" }
    else { $script:failed++; "FAIL $name -> $actual (expected $expected)" }
}
function Call($type, $method, $arguments) {
    $asm.GetType($type).GetMethod($method).Invoke($null, [object[]]$arguments)
}
function Text($reading) {
    if ($null -eq $reading) { 'ignored' } else { "$($reading.Battery) $($reading.State)" }
}

function Crc([byte[]]$data) {
    $c = [uint32]::MaxValue
    foreach ($b in (@([byte]0xA1) + $data)) {
        $c = $c -bxor $b
        foreach ($i in 1..8) {
            if ($c -band 1) { $c = ($c -shr 1) -bxor [uint32]3988292384 } else { $c = $c -shr 1 }
        }
    }
    [BitConverter]::GetBytes([uint32]($c -bxor [uint32]::MaxValue))
}
function Report($id, $offset, $value, [switch]$Checksum) {
    $r = New-Object byte[] 78
    $r[0] = $id
    $r[$offset] = $value
    if ($Checksum) { [Array]::Copy((Crc ([byte[]]$r[0..73])), 0, $r, 74, 4) }
    , $r
}
function Sense($report, $bluetooth) {
    Text (Call 'PlayStation' 'ParseDualSense' @($report.psobject.BaseObject, 78, $bluetooth))
}
function Shock($report, $bluetooth) {
    Text (Call 'PlayStation' 'ParseDualShock4' @($report.psobject.BaseObject, 78, $bluetooth))
}

"--- PS5"
Check "BT idle" (Sense (Report 0x31 54 0x07 -Checksum) $true) "75% Not charging"
Check "BT charging" (Sense (Report 0x31 54 0x14 -Checksum) $true) "45% Charging"
Check "BT full" (Sense (Report 0x31 54 0x2A -Checksum) $true) "100% Fully charged"
Check "USB idle" (Sense (Report 0x01 53 0x0A) $false) "100% Not charging"
Check "BT voltage" (Sense (Report 0x31 54 0xA0 -Checksum) $true) "? Charging paused: voltage or temperature"
Check "BT temperature" (Sense (Report 0x31 54 0xB0 -Checksum) $true) "? Charging paused: temperature"
Check "BT charge error" (Sense (Report 0x31 54 0xF0 -Checksum) $true) "? Charging error"
Check "BT unknown code" (Sense (Report 0x31 54 0x50 -Checksum) $true) "? Unknown"
$bad = Report 0x31 54 0x07 -Checksum; $bad[54] = 0x09
Check "BT damaged" (Sense $bad $true) "ignored"
Check "BT short report" (Sense (Report 0x01 30 0x05) $true) "ignored"

"--- PS4"
Check "USB idle" (Shock (Report 0x01 30 0x07) $false) "75% Not charging"
Check "USB charging" (Shock (Report 0x01 30 0x13) $false) "35% Charging"
Check "USB nearly done" (Shock (Report 0x01 30 0x1A) $false) "100% Charging"
Check "USB full" (Shock (Report 0x01 30 0x1B) $false) "100% Fully charged"
Check "USB error" (Shock (Report 0x01 30 0x1F) $false) "? Charging error"
Check "BT idle" (Shock (Report 0x11 32 0x02 -Checksum) $true) "25% Not charging"
Check "BT charging" (Shock (Report 0x11 32 0x14 -Checksum) $true) "45% Charging"
$bad = Report 0x11 32 0x02 -Checksum; $bad[32] = 0x09
Check "BT damaged" (Shock $bad $true) "ignored"

"--- Xbox (Windows report: percent, status 0 none 1 discharging 2 idle 3 charging, wireless)"
function FromReport($percent, $status, $wireless) {
    $r = Call 'Xbox' 'FromReport' @($percent, $status, $wireless)
    "$($r.Connection) $($r.Battery) $($r.State)"
}
Check "wireless idle" (FromReport 80 1 $true) "Wireless 80% Not charging"
Check "wired charging" (FromReport 40 3 $false) "Wired 40% Charging"
Check "full on cable" (FromReport 100 2 $false) "Wired 100% Fully charged"
Check "idle not full" (FromReport 60 2 $true) "Wireless 60% Not charging"
Check "nothing reported" (FromReport (-1) 0 $false) "Wired ? No battery reading"

"--- Xbox (XInput: battery type 1 wired 2 alkaline 3 NiMH 255 unknown, level 0..3)"
function FromXInput($type, $level) {
    $r = Call 'Xbox' 'FromXInput' @([byte]$type, [byte]$level)
    "$($r.Connection) $($r.Battery) $($r.State)"
}
Check "alkaline low" (FromXInput 2 1) "Wireless Low Charging unknown"
Check "nimh full" (FromXInput 3 3) "Wireless Full Charging unknown"
Check "wired or dongle" (FromXInput 1 3) "Wired ? No battery reading"
Check "unknown type" (FromXInput 255 0) "Wireless ? No battery reading"

"--- one row per controller"
$type = $asm.GetType('Reading')
function Row($connection, $battery, $id) {
    [Activator]::CreateInstance($type, [object[]]@($connection, $battery, 'Charging', $id, 'PS5'))
}
function Merged($rows) {
    $arr = [Array]::CreateInstance($type, $rows.Count)
    for ($i = 0; $i -lt $rows.Count; $i++) { $arr.SetValue($rows[$i].psobject.BaseObject, $i) }
    $out = $asm.GetType('Controllers').GetMethod('Merge').Invoke($null, [object[]]@(, $arr))
    ($out | ForEach-Object { "$($_.Connection) $($_.Battery)" }) -join ', '
}
Check "same pad twice" (Merged @((Row 'Bluetooth' '15%' 'A'), (Row 'USB' '15%' 'A'))) "USB 15%"
Check "two pads" (Merged @((Row 'Bluetooth' '15%' 'A'), (Row 'USB' '55%' 'B'))) "Bluetooth 15%, USB 55%"
Check "USB unreadable" (Merged @((Row 'USB' '?' 'A'), (Row 'Bluetooth' '15%' 'A'))) "Bluetooth 15%"
Check "no id" (Merged @((Row 'USB' '15%' $null), (Row 'Bluetooth' '15%' $null))) "USB 15%, Bluetooth 15%"

"--- popup contents"
function BadgeOf($battery, $state) {
    $r = [Activator]::CreateInstance($type, [object[]]@('USB', $battery, $state, 'A', 'PS5'))
    $x = Call 'Badge' 'From' @($r.psobject.BaseObject, 1)
    "$($x.Label) $($x.Level) $($x.Charging) $($x.Full)"
}
Check "percent" (BadgeOf '15%' 'Charging') "15% 15 True False"
Check "full" (BadgeOf '100%' 'Fully charged') "100% 100 False True"
Check "word level" (BadgeOf 'Medium' 'Charging unknown') "Medium 60 False False"
Check "unknown" (BadgeOf '?' 'No battery reading') "? -1 False False"

"--- reading loop, fed from a file in place of a controller"
$private = [Reflection.BindingFlags]'Static,NonPublic'
$modelType = $asm.GetType('PlayStation').GetNestedType('Model', 'NonPublic')
function ReadFrom($reports, $bluetooth, $dualSense, $dongle) {
    $file = Join-Path ([IO.Path]::GetTempPath()) ("cbread-" + [Guid]::NewGuid())
    $bytes = New-Object Collections.Generic.List[byte]
    foreach ($r in $reports) { $bytes.AddRange([byte[]]$r.psobject.BaseObject) }
    [IO.File]::WriteAllBytes($file, $bytes.ToArray())
    $stream = New-Object IO.FileStream $file, 'Open', 'Read', 'Read', 1, $true
    try {
        $model = [Activator]::CreateInstance($modelType, [object[]]@('Pad', $dualSense, $dongle))
        $method = $asm.GetType('PlayStation').GetMethod('ReadReport', $private)
        Text ($method.Invoke($null, [object[]]@($stream.psobject.BaseObject, 78, $bluetooth, $model.psobject.BaseObject, 'id')))
    }
    finally { $stream.Dispose(); Remove-Item $file }
}
$damaged = Report 0x31 54 0x07 -Checksum; $damaged[54] = 0x09
$good = Report 0x31 54 0x03 -Checksum
Check "skips damaged, takes next" (ReadFrom @($damaged, $good) $true $true $false) "35% Not charging"
Check "waits past short report" (ReadFrom @((Report 0x01 30 0), $good) $true $true $false) "35% Not charging"
Check "silent controller" (ReadFrom @() $true $true $false) "? No battery data, try again"
Check "adapter with no pad" (ReadFrom @(, (Report 0x01 31 0x04)) $false $false $true) "ignored"
Check "adapter with a pad" (ReadFrom @(, (Report 0x01 30 0x05)) $false $false $true) "55% Not charging"

"--- choosing between the two Xbox sources"
$listType = [Collections.Generic.List`1].MakeGenericType($type)
function ListOf($items) {
    $list = [Activator]::CreateInstance($listType)
    foreach ($i in $items) {
        $list.Add([Activator]::CreateInstance($type, [object[]]@($i[0], $i[1], 's', $i[2], 'Xbox')))
    }
    , $list
}
function Combined($windows, $xinput) {
    $out = Call 'Xbox' 'Combine' @((ListOf $windows).psobject.BaseObject, (ListOf $xinput).psobject.BaseObject)
    ($out | ForEach-Object { "$($_.Battery)@$($_.Id)" }) -join ', '
}
Check "Windows list empty" (Combined @() @(, @('Wireless', 'Low', 'xinput-0'))) "Low@xinput-0"
Check "Windows lists fewer" (Combined @(, @('Wireless', '80%', 'w1')) @(@('Wireless', 'Low', 'xinput-0'), @('Wired', '?', 'xinput-1'))) "Low@xinput-0, ?@xinput-1"
Check "one pad, id stays put" (Combined @(, @('Wireless', '80%', 'w1')) @(, @('Wireless', 'Low', 'xinput-0'))) "80%@xinput-0"
Check "one pad, gap filled" (Combined @(, @('Wireless', '?', 'w1')) @(, @('Wireless', 'Low', 'xinput-0'))) "Low@xinput-0"
Check "only Windows sees it" (Combined @(, @('Wireless', '80%', 'w1')) @()) "80%@w1"

"--- one broken source"
$sourceType = [Func`1].MakeGenericType($listType)
function Collected($block) {
    $source = [Management.Automation.LanguagePrimitives]::ConvertTo($block, $sourceType)
    $out = Call 'Controllers' 'Collect' @('Xbox', $source)
    ($out | ForEach-Object { "$($_.Name) $($_.Connection) $($_.State)" }) -join ', '
}
Check "failure becomes a row" (Collected { throw 'boom' }) "Xbox - Check failed: boom"

"--- popup skips error rows"
$choiceType = $asm.GetType('PopupChoices')
function Choices($on, $size) { [Activator]::CreateInstance($choiceType, [object[]]@($on, $size, $null)) }
function Badges($items, $choices) {
    @(Call 'Overlay' 'Badges' @((ListOf $items).psobject.BaseObject, $choices.psobject.BaseObject))
}
function Numbers($items, $choices) { (Badges $items $choices | ForEach-Object { $_.Number }) -join ',' }
$three = @(@('USB', '15%', 'a'), @('USB', '50%', 'b'), @('USB', '90%', 'c'))
$all = Choices $true 100
Check "error row left out" (Numbers @(@('USB', '15%', 'a'), @('-', '?', 'error-Xbox')) $all) "1"
Check "everyone ticked" (Numbers $three $all) "1,2,3"
Check "one unticked keeps numbers" (Numbers $three $all.With('b', $false)) "1,3"
Check "only one ticked" (Numbers $three (Choices $false 100).With('c', $true)) "3"
Check "header off clears ticks" (Numbers $three $all.With('b', $true).All($false)) ""
Check "size is limited" "$((Choices $true 10).Size) $((Choices $true 999).Size)" "60 200"
Check "opacity is limited" "$($all.Faded(5).Opacity) $($all.Faded(500).Opacity) $($all.Faded(60).Opacity) $($all.Opacity)" "10 100 60 80"
Check "choices keep their opacity" "$($all.Faded(50).With('b', $false).Resized(120).All($true).Opacity) $($all.Faded(50).Resized(120).Size)" "50 120"

"--- popup layout"
function Width($label, $state) {
    $r = [Activator]::CreateInstance($type, [object[]]@('USB', $label, $state, 'a', 'PS5'))
    $list = [Activator]::CreateInstance([Collections.Generic.List`1].MakeGenericType($asm.GetType('Badge')))
    $list.Add((Call 'Badge' 'From' @($r.psobject.BaseObject, 1)))
    (Call 'Overlay' 'ContentSize' @(, $list.psobject.BaseObject)).Width
}
Check "no room kept for a missing mark" ((Width '15%' 'Not charging') -lt (Width '15%' 'Charging')) $true
Check "width follows the text" ((Width '5%' 'Charging') -lt (Width '100%' 'Charging')) $true
Check "narrower than before" ((Width '15%' 'Charging') -lt 120) $true

"--- overlay position"
Add-Type -AssemblyName System.Drawing
$posType = $asm.GetType('OverlayPosition')
function Place($corner, $gapX, $gapY) { [Activator]::CreateInstance($posType, [object[]]@($corner, $gapX, $gapY, $null)) }
function Box($r) { "$($r.X),$($r.Y)" }
$area = [Drawing.Rectangle]::new(0, 0, 1000, 800)
$box = [Drawing.Size]::new(100, 50)
$default = $posType.GetField('Default').GetValue($null)
Check "starts bottom-right" (Box $default.BoundsFor($area, $box, [single]1)) "886,736"
Check "gap follows screen scaling" (Box $default.BoundsFor($area, $box, [single]2)) "872,722"
Check "keeps clear of a taskbar" (Box $default.BoundsFor([Drawing.Rectangle]::new(0, 40, 1000, 760), $box, [single]1)) "886,736"
Check "top-left" (Box (Place 0 100 60).BoundsFor($area, $box, [single]1)) "100,60"
Check "top-right" (Box (Place 1 100 60).BoundsFor($area, $box, [single]1)) "800,60"
Check "bottom-left" (Box (Place 2 100 60).BoundsFor($area, $box, [single]1)) "100,690"
Check "same place at another scaling" (Box (Place 0 100 60).BoundsFor($area, $box, [single]1.5)) "150,90"
Check "stays on a smaller screen" (Box (Place 3 3000 3000).BoundsFor($area, $box, [single]1)) "0,0"
function Dropped($x, $y, $scaling = 1) {
    $p = Call 'OverlayPosition' 'Of' @([Drawing.Rectangle]::new($x, $y, 100, 50), $area, [single]$scaling, $null)
    "$($p.Corner) $($p.GapX) $($p.GapY)"
}
Check "dropped near the top-left" (Dropped 100 60) "0 100 60"
Check "dropped near the top-right" (Dropped 800 60) "1 100 60"
Check "dropped near the bottom-left" (Dropped 100 690) "2 100 60"
Check "dropped near the bottom-right" (Dropped 800 690) "3 100 60"
Check "nearest corner by the middle" (Dropped 460 380) "3 440 370"
Check "a tiny gap becomes the usual one" (Dropped 5 3) "0 14 14"
Check "flush against the corner becomes the usual gap" (Dropped 900 750) "3 14 14"
Check "gaps are kept at normal scaling" (Dropped 150 90 1.5) "0 100 60"
Check "choices keep their place" (Choices $true 100).Moved((Place 0 60 30)).With('b', $false).All($true).Resized(120).Faded(50).Position.Corner 0

"--- moving the overlay"
Add-Type -Name Msg -Namespace Test -MemberDefinition @'
[DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr window, int message, IntPtr a, IntPtr b);
[DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr window, int index);
'@
$overlay = [Activator]::CreateInstance($asm.GetType('Overlay'))
[void]$overlay.Handle
function Hit { [int64][Test.Msg]::SendMessage($overlay.Handle, 0x84, [IntPtr]::Zero, [IntPtr]::Zero) }
function ClickThrough { ([Test.Msg]::GetWindowLong($overlay.Handle, -20) -band 0x20) -ne 0 }
Check "clicks pass through normally" "$(ClickThrough) $((Hit) -ne 2)" "True True"
$overlay.SetMoveMode($true)
Check "clickable and draggable while moving" "$($overlay.MoveMode) $(ClickThrough) $(Hit)" "True False 2"
$script:dropped = $null
$overlay.Moved = [Management.Automation.LanguagePrimitives]::ConvertTo({ param($p) $script:dropped = $p }, [Action``1].MakeGenericType($posType))
$overlay.Bounds = [Drawing.Rectangle]::new(100, 100, 176, 135)
[void][Test.Msg]::SendMessage($overlay.Handle, 0x231, [IntPtr]::Zero, [IntPtr]::Zero) # starts moving
[void][Test.Msg]::SendMessage($overlay.Handle, 0x232, [IntPtr]::Zero, [IntPtr]::Zero) # lets go
Check "letting go reports the new place" "$($script:dropped.Corner)" "0"
$overlay.SetMoveMode($false)
$script:dropped = $null
[void][Test.Msg]::SendMessage($overlay.Handle, 0x232, [IntPtr]::Zero, [IntPtr]::Zero)
Check "click-through again after moving" "$(ClickThrough) $((Hit) -ne 2) [$($script:dropped)]" "True True []"
Check "two examples when nothing is shown" ((Call 'Overlay' 'Examples' @()).Count) 2
$overlay.Dispose()

"--- staying above a full-screen game"
# A second overlay stands in for the game: it shows off screen without taking focus.
Add-Type -Name Order -Namespace Test -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
function Covers($other, $window) { Call 'WindowOrder' 'Covers' @($other, $window) }
function ToTop($window) { [void][Test.Order]::SetWindowPos($window, [IntPtr](-1), 0, 0, 0, 0, 0x13) }
function OffScreen($x = -4000) {
    $w = [Activator]::CreateInstance($asm.GetType('Overlay'))
    $w.Show()
    $w.Bounds = [Drawing.Rectangle]::new($x, -4000, 176, 40)
    $w
}
$overlay = OffScreen
$game = OffScreen
ToTop $game.Handle
Check "a game that goes back on top covers the overlay" (Covers $game.Handle $overlay.Handle) $true
$overlay.RaiseIfCoveredBy($game.Handle)
Check "the overlay gets back above it" (Covers $game.Handle $overlay.Handle) $false
ToTop $game.Handle
$game.Left = -3000
Check "a window elsewhere on the screen is left alone" (Covers $game.Handle $overlay.Handle) $false
$game.Left = -4000
$game.Hide()
Check "a hidden window does not count" (Covers $game.Handle $overlay.Handle) $false
Check "no window in front, nothing to do" (Covers ([IntPtr]::Zero) $overlay.Handle) $false
Check "knows its own windows" (Call 'WindowOrder' 'IsOurs' @($overlay.Handle)) $true
Add-Type -Name Shell -Namespace Test -MemberDefinition '[DllImport("user32.dll")] public static extern IntPtr GetShellWindow();'
Check "knows another program's window" (Call 'WindowOrder' 'IsOurs' @([Test.Shell]::GetShellWindow())) $false
$watch = $asm.GetType('Overlay').GetField('onTop', [Reflection.BindingFlags]'Instance,NonPublic').GetValue($overlay)
Check "watches often while shown" "$($watch.Enabled) $($watch.Interval -le 500)" "True True"
$overlay.Hide()
Check "stops watching while hidden" $watch.Enabled $false
$overlay.Dispose(); $game.Dispose()

"--- table"
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$grid = [Activator]::CreateInstance($asm.GetType('ControllerGrid'), [object[]]@([single]1.0))
$grid.Size = New-Object Drawing.Size 900, 300
[void]$grid.Handle
$noNotes = New-Object 'System.Collections.Generic.Dictionary[string,string]'
function Pads($ids) {
    $list = ListOf @()
    foreach ($id in $ids) {
        $list.Add([Activator]::CreateInstance($type, [object[]]@('USB', '50%', 's', $id, $id)))
    }
    , $list
}
function Order { ($grid.Rows | ForEach-Object { $_.Cells['Controller'].Value }) -join ', ' }
$grid.Display((Pads @('b', 'c')).psobject.BaseObject, $noNotes)
$grid.Display((Pads @('a', 'b', 'c')).psobject.BaseObject, $noNotes)
Check "rows follow the numbering" (Order) "a #1, b #2, c #3"
$grid.CurrentCell = $grid.Rows[2].Cells['Notes']
[void]$grid.BeginEdit($false)
$grid.EditingControl.Text = 'typing'
$grid.Display((Pads @('b', 'c')).psobject.BaseObject, $noNotes)
Check "still typing after another pad left" ($grid.IsCurrentCellInEditMode -and $grid.EditingControl.Text -eq 'typing') $true
Check "the one that left says so" (($grid.Rows | ForEach-Object { $_.Cells['Status'].Value }) -contains 'Disconnected') $true
$grid.Display((Pads @('b', 'c', 'd')).psobject.BaseObject, $noNotes)
Check "still typing after a pad joined" ($grid.IsCurrentCellInEditMode -and $grid.EditingControl.Text -eq 'typing') $true
[void]$grid.EndEdit()
$grid.Display((Pads @('b', 'c', 'd')).psobject.BaseObject, $noNotes)
Check "left pad removed afterwards" (Order) "b #1, c #2, d #3"
Check "note still there" $grid.Rows[1].Cells['Notes'].Value 'typing'
$anonymous = ListOf @()
$anonymous.Add([Activator]::CreateInstance($type, [object[]]@('USB', '?', 's', $null, 'PS5')))
$grid.Display($anonymous.psobject.BaseObject, $noNotes)
Check "no note on an unknown pad" $grid.Rows[0].Cells['Notes'].ReadOnly $true

$grid.Display((Pads @('b', 'c')).psobject.BaseObject, $noNotes)
function Ticks { ($grid.Rows | ForEach-Object { [bool]$_.Cells['Popup'].Value }) -join ' ' }
$grid.ShowChoices((Choices $true 100))
Check "all ticked" "$(Ticks) / $($grid.PopupSwitch.CheckState)" "True True / Checked"
$grid.ShowChoices((Choices $true 100).With('c', $false))
Check "some ticked" "$(Ticks) / $($grid.PopupSwitch.CheckState)" "True False / Indeterminate"
$grid.ShowChoices((Choices $false 150))
Check "none ticked" "$(Ticks) / $($grid.PopupSwitch.CheckState)" "False False / Unchecked"
Check "header box says it is for all" $grid.PopupSwitch.Text "All overlay"
$script:clicked = ''
$grid.PopupTicked = [Action[string, bool]] { param($id, $on) $script:clicked = "$id $on" }
$toggle = $asm.GetType('ControllerGrid').GetMethod('ToggleRow', [Reflection.BindingFlags]'Instance,NonPublic')
[void]$toggle.Invoke($grid.psobject.BaseObject, [object[]]@($grid.Rows[1].psobject.BaseObject))
Check "clicking a row tick" $script:clicked "c True"
Check "lines between columns" "$($grid.CellBorderStyle)" "Single"
$grid.Dispose()

"--- column widths"
function Fit($available) {
    $widths = Call 'ColumnFit' 'Widths' @([int[]](100, 80, 60), [int[]](50, 40, 60), [int]$available, 2, [int[]](2, 1, 0))
    $widths -join ' '
}
Check "spare space goes to notes" (Fit 300) "100 80 120"
Check "exact fit" (Fit 240) "100 80 60"
Check "shrinks in order" (Fit 210) "100 50 60"
Check "shrinks the next one too" (Fit 180) "80 40 60"
Check "never below the smallest" (Fit 20) "50 40 60"

$form = New-Object Windows.Forms.Form
$form.Font = New-Object Drawing.Font 'Segoe UI', 9
$table = [Activator]::CreateInstance($asm.GetType('ControllerGrid'), [object[]]@([single]1.0))
$table.Font = $form.Font
$table.Dock = 'None'
$table.Size = New-Object Drawing.Size 640, 200
[void]$table.Handle
$pads = Pads @('b', 'c')
function Total { ($table.Columns | Measure-Object -Property Width -Sum).Sum }
function Wide($name) { $table.Columns[$name].Width }
function Sideways { @($table.Controls | Where-Object { $_ -is [Windows.Forms.HScrollBar] -and $_.Visible }).Count }
$table.Display($pads.psobject.BaseObject, $noNotes)
$empty = $table.PreferredTotal
Check "no note, narrow table" ($empty -lt 640) $true
Check "status fits its words" ((Wide 'Status') -lt 110) $true
Check "popup column is narrow" ((Wide 'Popup') -lt 120) $true
$table.Size = New-Object Drawing.Size 480, 200
Check "fits a narrow window" ((Total) -lt 480) $true
[Windows.Forms.Application]::DoEvents()
Check "no sideways scrolling" (Sideways) 0
$table.Size = New-Object Drawing.Size 640, 200
$table.Rows[0].Cells['Notes'].Value = 'the blue controller from the drawer'
$table.Arrange()
Check "a note widens the table" ($table.PreferredTotal -gt $empty + 100) $true
$table.Columns['Controller'].Width = 150
$table.Display($pads.psobject.BaseObject, $noNotes)
Check "a dragged column keeps its width" (Wide 'Controller') 150
$table.Dispose(); $form.Dispose()

"--- bottom bar"
$bar = [Activator]::CreateInstance($asm.GetType('BottomBar'), [object[]]@([single]1.0))
$script:moved = 0
$script:ticked = @()
$bar.SizeChosen = [Action[int]] { param($v) $script:moved = $v }
$bar.AutoStartChosen = [Action[bool]] { param($on) $script:ticked += $on }
$bar.Percent = 150
Check "shows the saved size" "$($bar.Percent) $($bar.Readout)" "150 150%"
Check "setting it is not a change" $script:moved 0
$bar.Slider.Value = 8
Check "sliding reports the size" "$($script:moved) $($bar.Readout)" "80 80%"
$script:faded = 0
$bar.OpacityChosen = [Action[int]] { param($v) $script:faded = $v }
$bar.OpacityPercent = 50
Check "shows the saved opacity" "$($bar.OpacityPercent) $($bar.OpacityReadout)" "50 50%"
Check "setting the opacity is not a change" $script:faded 0
$bar.OpacitySlider.Value = 9
Check "sliding reports the opacity" "$($script:faded) $($bar.OpacityReadout) $($bar.Percent)" "90 90% 80"
Check "start with Windows is off" $bar.AutoStart $false
$bar.AutoStart = $true
Check "setting the tick is not a change" $script:ticked.Count 0
$bar.StartBox.Checked = $false
Check "unticking is reported" ($script:ticked -join ' ') "False"
$bar.Size = New-Object Drawing.Size 640, 32 # the smallest the window goes
$bar.PerformLayout()
Check "start box is at the far left" ($bar.StartBox.Left -lt 20 -and $bar.StartBox.Right -lt $bar.Slider.Parent.Left) $true
Check "move box sits between them" ($bar.MoveBox.Left -gt $bar.StartBox.Right -and $bar.MoveBox.Right -lt $bar.Slider.Parent.Left) $true
$script:moving = @()
$bar.MoveChosen = [Action[bool]] { param($on) $script:moving += $on }
$bar.Moving = $true
Check "setting the move tick is not a change" $script:moving.Count 0
$bar.MoveBox.Checked = $false
Check "unticking move is reported" ($script:moving -join " ") "False"
$bar.Dispose()

"--- start with Windows"
$root = 'Software\ControllerBatteryTest'
[Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($root, $false)
$exePath = 'C:\Apps\My Tools\ControllerBattery.exe'
Check "startup command opens in the tray" (Call 'Startup' 'Command' @($exePath)) "`"$exePath`" --tray"
Check "off before it is ticked" (Call 'Startup' 'IsOn' @($exePath, $root)) $false
Call 'Startup' 'Set' @($exePath, $true, $root)
Check "on after ticking" (Call 'Startup' 'IsOn' @($exePath, $root)) $true
Check "another copy of the exe is not on" (Call 'Startup' 'IsOn' @('D:\other\ControllerBattery.exe', $root)) $false
$approved = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey("$root\Explorer\StartupApproved\Run")
$approved.SetValue('ControllerBattery', [byte[]](3, 0, 0, 0), 'Binary')
Check "switched off in Task Manager shows as off" (Call 'Startup' 'IsOn' @($exePath, $root)) $false
Call 'Startup' 'Set' @($exePath, $true, $root)
Check "ticking again switches it back on" (Call 'Startup' 'IsOn' @($exePath, $root)) $true
Call 'Startup' 'Set' @($exePath, $false, $root)
Check "off after unticking" (Call 'Startup' 'IsOn' @($exePath, $root)) $false
$approved.Close()
[Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($root, $false)

"--- first open"
$fresh = [IO.Path]::Combine([IO.Path]::GetTempPath(), "cb-first-" + [Guid]::NewGuid().ToString('N'))
Check "new PC gets the welcome" (Call 'Welcome' 'Needed' @($fresh)) $true
Call 'Welcome' 'Done' @($fresh)
Check "only once" (Call 'Welcome' 'Needed' @($fresh)) $false
Check "a direct download offers the Store even after the welcome" (Call 'UpdateCheck' 'StorePromptNeeded' @($fresh)) $true
Call 'UpdateCheck' 'RememberStorePrompt' @($fresh)
Check "the Store offer is shown only once" (Call 'UpdateCheck' 'StorePromptNeeded' @($fresh)) $false
Remove-Item $fresh -Recurse -Force

"--- about box and version"
$aboutType = $asm.GetType('About')
$aboutText = $aboutType.GetProperty('Text').GetValue($null)
$version = $aboutType.GetProperty('Version').GetValue($null)
Check "version" $version "1.0.7"
Check "exe carries the version" ([Diagnostics.FileVersionInfo]::GetVersionInfo($Exe).ProductVersion) "1.0.7"
$paths = @($asm.GetCustomAttributesData() | Where-Object { $_.AttributeType.Name -eq 'DefaultDllImportSearchPathsAttribute' })
Check "loads Windows DLLs from System32 only" "$($paths.Count) $($paths[0].ConstructorArguments[0].Value)" "1 2048"
Check "one icon is made and reused" ([object]::ReferenceEquals((Call 'Icons' 'App' @()), (Call 'Icons' 'App' @()))) $true
Check "exe names its maker" ([Diagnostics.FileVersionInfo]::GetVersionInfo($Exe).CompanyName) "Adrin Paudel"
foreach ($needed in @('1.0.7', 'controller-battery/privacy-policy', 'controller-battery/terms-of-service', 'controller-battery/support', '%APPDATA%\ControllerBattery', 'Adrin Paudel', 'WHAT IT DOES NOT DO', 'Microsoft Store edition checks for updates', 'no controller data or telemetry',
        'USE AT YOUR OWN RISK', 'no warranty', 'build the app', 'GET THE OFFICIAL VERSION', 'SHA-256',
        'https://github.com/AdrinPaudel/controller-battery', 'https://apps.paudeladrin.com.np/controller-battery', 'https://apps.microsoft.com/detail/9N8VS24WZCC3')) {
    Check "about box mentions $needed" $aboutText.Contains($needed) $true
}
Check "about box says overlay, not popup" ($aboutText.ToLower().Contains('popup') -or $aboutText.ToLower().Contains('pop-up')) $false

"--- title bar button"
$spot = Call 'TitleButton' 'Place' @([Drawing.Rectangle]::new(100, 50, 600, 300), [Drawing.Rectangle]::new(450, 1, 140, 30), [int]32)
Check "sits just left of minimize" "$($spot.X) $($spot.Y) $($spot.Width) $($spot.Height)" "518 51 32 30"
# The app is DPI aware; Windows reports the title bar in real pixels, so the test must be too.
Add-Type -Name Dpi -Namespace Test -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();'
[void][Test.Dpi]::SetProcessDPIAware()
$window = New-Object Windows.Forms.Form
$window.ShowInTaskbar = $false
$window.StartPosition = 'Manual'
$window.Location = New-Object Drawing.Point -4000, -4000
$window.Size = New-Object Drawing.Size 700, 250
$button = [Activator]::CreateInstance($asm.GetType('TitleButton'), [object[]]@($window.psobject.BaseObject, [single]1.0))
$window.Show(); [Windows.Forms.Application]::DoEvents()
Check "shows with the window" $button.Visible $true
"      window $($window.Bounds) client top $($window.PointToScreen([Drawing.Point]::Empty).Y) button $($button.Bounds)"
Check "is in the title bar" ($button.Top -ge $window.Top -and $button.Bottom -le $window.PointToScreen([Drawing.Point]::Empty).Y) $true
Check "is in the right half" ($button.Left -gt $window.Left + 350 -and $button.Right -lt $window.Right - 60) $true
$before = $button.Bounds
$window.Left = -3600; $window.Width = 900; [Windows.Forms.Application]::DoEvents()
# DWM can return a different caption area after a move. Check against the new
# caption bounds instead of assuming that the button tracks the width delta.
$captionMethod = $button.GetType().GetMethod('CaptionButtons', [Reflection.BindingFlags]'Instance, NonPublic')
$caption = $captionMethod.Invoke($button, $null)
$expected = Call 'TitleButton' 'Place' @($window.Bounds, $caption, $button.Width)
Check "moves after a window move and resize" ($button.Bounds -ne $before) $true
Check "follows a move and resize" $button.Bounds $expected
$window.Hide(); [Windows.Forms.Application]::DoEvents()
Check "hides with the window" $button.Visible $false
$window.Show(); [Windows.Forms.Application]::DoEvents()
Check "comes back with the window" $button.Visible $true
$window.Dispose()

"--- saved data"
$folder = Join-Path ([IO.Path]::GetTempPath()) ("cbtest-" + [Guid]::NewGuid())
$popupFile = [string](Join-Path $folder 'popup.txt')
$notesFile = [string](Join-Path $folder 'notes.txt')
function Loaded {
    $c = Call 'Settings' 'Load' @($popupFile)
    "$($c.DefaultOn) $($c.Size) $($c.Opacity) a=$($c.IsOn('a')) b=$($c.IsOn('b'))"
}
Check "popup default off" (Loaded) "False 100 80 a=False b=False"
[void](New-Item -ItemType Directory $folder)
[IO.File]::WriteAllText($popupFile, 'on')
Check "old setting file still read" (Loaded) "True 100 80 a=True b=True"
$first = Call 'Settings' 'Load' @($popupFile)
Check "no place saved means bottom-right" "$($first.Position.Corner) $($first.Position.GapX) $($first.Position.GapY) [$($first.Position.Monitor)]" "3 14 14 []"
$saved = (Choices $true 140).Faded(60).With('b', $false)
[void](Call 'Settings' 'Save' @($popupFile, $saved.psobject.BaseObject))
Check "choices saved" (Loaded) "True 140 60 a=True b=False"
$placed = $saved.Moved([Activator]::CreateInstance($posType, [object[]]@(1, 90, 40, "\\.\DISPLAY2")))
[void](Call 'Settings' 'Save' @($popupFile, $placed.psobject.BaseObject))
$back = Call 'Settings' 'Load' @($popupFile)
Check "place saved" "$($back.Position.Corner) $($back.Position.GapX) $($back.Position.GapY) $($back.Position.Monitor)" '1 90 40 \\.\DISPLAY2'
Check "no notes yet" (Call 'Notes' 'Load' @($notesFile)).Count 0
$notes = New-Object 'System.Collections.Generic.Dictionary[string,string]'
$notes['aa11'] = 'blue one'
$notes['bb22'] = "two`twords`nand a line"
$notes['cc33'] = ''
[void](Call 'Notes' 'Save' @($notesFile, $notes.psobject.BaseObject))
$back = Call 'Notes' 'Load' @($notesFile)
Check "note saved" $back['aa11'] 'blue one'
Check "tabs and lines cleaned" $back['bb22'] 'two words and a line'
Check "empty note dropped" $back.ContainsKey('cc33') $false
Check "no temp file left" (Test-Path ($notesFile + '.tmp')) $false
[void](Call 'Notes' 'Save' @($notesFile, $notes.psobject.BaseObject))
Check "second save replaces" (Call 'Notes' 'Load' @($notesFile))['aa11'] 'blue one'

$storeType = $asm.GetType('NoteStore')
$store = [Activator]::CreateInstance($storeType, [object[]]@($notesFile))
$lock = [IO.File]::Open($notesFile, 'Open', 'ReadWrite', 'None')
$loadFailed = $false; try { $store.Load() } catch { $loadFailed = $true }
$saveFailed = $false; try { $store.Set('dd44', 'new one') } catch { $saveFailed = $true }
$lock.Dispose()
Check "locked file is reported" "$loadFailed $saveFailed" 'True True'
$store.Set('ee55', 'later one')
$back = Call 'Notes' 'Load' @($notesFile)
Check "old notes survive" $back['aa11'] 'blue one'
Check "notes typed meanwhile kept" "$($back['dd44']), $($back['ee55'])" 'new one, later one'
Remove-Item $folder -Recurse

"--- notes hint and address"
Check "address is written like a MAC" (Call 'Reading' 'Mac' @('a1b2c3d4e5f6')) 'A1:B2:C3:D4:E5:F6'
foreach ($notMac in 'xinput-0', 'PS5-0', '\\?\hid#vid_1234', 'a1b2c3d4e5fz') {
    Check "no address for $notMac" ($null -eq (Call 'Reading' 'Mac' @($notMac))) $true
}
$table = [Activator]::CreateInstance($asm.GetType('ControllerGrid'), [object[]]@([single]1.0))
$pads = Pads @('a1b2c3d4e5f6', 'xinput-0')
$table.Display($pads.psobject.BaseObject, $noNotes)
Check "empty note invites typing" $table.HintFor(0) 'Add note'
$table.Rows[0].Cells['Notes'].Value = 'blue one'
Check "a written note has no hint" ($null -eq $table.HintFor(0)) $true
Check "the hint is not saved as a note" "$($table.Rows[1].Cells['Notes'].Value)" ''
Check "clicking a controller shows its address" ($table.AddressLines(0) -join ' / ') 'MAC address: A1:B2:C3:D4:E5:F6 / Note and overlay are remembered for specific MAC addresses'
Check "says so when there is none" ($table.AddressLines(1) -join ' / ') 'Windows does not give an address for this controller'
$withMac = $table.AddressItems(0)
Check "address menu has two lines, no copy button" (($withMac | ForEach-Object { $_.Text }) -join ' / ') 'MAC address: A1:B2:C3:D4:E5:F6 / Note and overlay are remembered for specific MAC addresses'
Check "the address line is clickable and says so" "$($withMac[0].Enabled) $($withMac[0].ToolTipText)" 'True Click to copy'
Check "the explanation line is plain text" $withMac[1].Enabled $false
$noMac = $table.AddressItems(1)
Check "nothing to copy without an address" "$($noMac.Count) $($noMac[0].Enabled)" '1 False'
$table.Dispose()

"--- updated time"
$clock = [Activator]::CreateInstance($asm.GetType('ControllerGrid'), [object[]]@([single]1.0))
$clock.Display((Pads @('a1b2c3d4e5f6')).psobject.BaseObject, $noNotes)
Check "time starts as 24 hour and says so" ("$($clock.Rows[0].Cells['Updated'].Value)" -match '^\d\d:\d\d:\d\d \(24HR\)$') $true
$clock.SwitchClock()
Check "a click switches to AM/PM and says which" ("$($clock.Rows[0].Cells['Updated'].Value)" -match '^\d{1,2}:\d\d:\d\d \((AM|PM)\)$') $true
$clock.Display((Pads @('a1b2c3d4e5f6')).psobject.BaseObject, $noNotes)
Check "a refresh keeps AM/PM" ("$($clock.Rows[0].Cells['Updated'].Value)" -match '\((AM|PM)\)$') $true
$clock.SwitchClock()
Check "another click goes back to 24 hour" ("$($clock.Rows[0].Cells['Updated'].Value)" -match '^\d\d:\d\d:\d\d \(24HR\)$') $true
$clock.Dispose()

"--- Store startup"
Check "plain exe has no package" (Call 'StoreStartup' 'IsPackaged' @()) $false
Check "not started by a Store sign-in outside the Store" (Call 'StoreStartup' 'StartedAtSignIn' @()) $false
foreach ($state in 2, 4) { Check "startup state $state needs no message" ($null -eq (Call 'StoreStartup' 'Problem' @($state))) $true }
Check "switched off in Windows says where to turn it on" ((Call 'StoreStartup' 'Problem' @(1)) -match 'Settings > Apps > Startup') $true
Check "blocked by an organisation says so" ((Call 'StoreStartup' 'Problem' @(3)) -match 'organisation') $true
Check "any other state still gives a message" ($null -ne (Call 'StoreStartup' 'Problem' @(0))) $true

"--- Store package"
$storeFolder = [IO.Path]::Combine($PSScriptRoot, '..', 'store')
[xml]$manifest = [IO.File]::ReadAllText([IO.Path]::Combine($storeFolder, 'AppxManifest.xml'))
$ns = New-Object Xml.XmlNamespaceManager($manifest.NameTable)
$ns.AddNamespace('m', 'http://schemas.microsoft.com/appx/manifest/foundation/windows10')
$ns.AddNamespace('uap', 'http://schemas.microsoft.com/appx/manifest/uap/windows10')
$ns.AddNamespace('rescap', 'http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities')
$ns.AddNamespace('desktop', 'http://schemas.microsoft.com/appx/manifest/desktop/windows10')
Check "package version follows the app version" $manifest.SelectSingleNode('//m:Identity', $ns).GetAttribute('Version') "$version.0"
Check "package starts the app's exe" $manifest.SelectSingleNode('//m:Application', $ns).GetAttribute('Executable') 'ControllerBattery.exe'
Check "package runs as a normal desktop app" ($null -ne $manifest.SelectSingleNode('//rescap:Capability[@Name="runFullTrust"]', $ns)) $true
$taskId = $asm.GetType('StoreStartup').GetField('TaskId').GetRawConstantValue()
Check "manifest declares the startup task the app asks for" $manifest.SelectSingleNode('//desktop:StartupTask', $ns).GetAttribute('TaskId') $taskId
Check "startup is off until the user ticks the box" $manifest.SelectSingleNode('//desktop:StartupTask', $ns).GetAttribute('Enabled') 'false'
$images = @($manifest.SelectNodes('//@Square44x44Logo | //@Square150x150Logo | //@Wide310x150Logo', $ns) | ForEach-Object { $_.Value })
$images += $manifest.SelectSingleNode('//m:Properties/m:Logo', $ns).InnerText
Check "manifest names its four logos" $images.Count 4
foreach ($image in $images) {
    Check "logo exists: $image" ([IO.File]::Exists([IO.Path]::Combine($storeFolder, $image))) $true
}

"--- settings folder"
$appData = [IO.Path]::Combine([IO.Path]::GetTempPath(), "cb-appdata-" + [Guid]::NewGuid().ToString('N'))
$oldFolder = [IO.Path]::Combine($appData, 'PS5Battery')
$newFolder = [IO.Path]::Combine($appData, 'ControllerBattery')
Check "new PC uses the new name" (Call 'Settings' 'Folder' @($appData)) $newFolder
[void][IO.Directory]::CreateDirectory($oldFolder)
[IO.File]::WriteAllText([IO.Path]::Combine($oldFolder, 'notes.txt'), "aa11`tblue one")
$lock = [IO.File]::Open([IO.Path]::Combine($oldFolder, 'notes.txt'), 'Open', 'Read', 'None')
Check "old folder is used while it cannot be renamed" (Call 'Settings' 'Folder' @($appData)) $oldFolder
$lock.Dispose()
Check "old folder is renamed" (Call 'Settings' 'Folder' @($appData)) $newFolder
Check "notes come along" (Call 'Notes' 'Load' @([IO.Path]::Combine($newFolder, 'notes.txt')))['aa11'] 'blue one'
Check "old folder is gone" ([IO.Directory]::Exists($oldFolder)) $false
[void][IO.Directory]::CreateDirectory($oldFolder)
Check "an existing new folder wins" (Call 'Settings' 'Folder' @($appData)) $newFolder
Check "and the old one is left alone" ([IO.Directory]::Exists($oldFolder)) $true
Remove-Item $appData -Recurse

""
"failed: $($script:failed)"
exit $script:failed
