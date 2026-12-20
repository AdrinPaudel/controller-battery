; Builds ControllerBattery-Setup.exe with Inno Setup 6. Run build.cmd first.
#define AppName "Controller Battery"
#define AppExe "ControllerBattery.exe"
#define AppVersion "1.0.5"
#define AppUrl "https://github.com/AdrinPaudel/controller-battery"

[Setup]
AppId={{7B0E3B1C-5B7E-4C55-9D0B-3A4C6E1F2D90}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Adrin Paudel
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
DisableDirPage=no
DisableProgramGroupPage=yes
; Installs for this user without an administrator, or for everyone if chosen.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
MinVersion=10.0
ArchitecturesInstallIn64BitMode=x64compatible
AppMutex=ControllerBattery.SingleInstance
LicenseFile=LICENSE
OutputDir=.
OutputBaseFilename=ControllerBattery-Setup
SetupIconFile=src\icon.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Messages]
; Pressing X only hides the app, so say how to really close it.
SetupAppRunningError=%1 is still running.%n%nRight-click its icon near the clock, choose Close, then click OK.
UninstallAppRunningError=%1 is still running.%n%nRight-click its icon near the clock, choose Close, then click OK.

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"
Name: "startup"; Description: "Start with Windows (stays hidden in the tray)"; Flags: unchecked

[Files]
Source: "{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
; The Start menu shortcut is what makes the app show up in Windows search.
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; The same startup entry the app's own "Start with Windows" box makes. Ticking it here
; also clears an old "off" from Task Manager.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "ControllerBattery"; ValueType: string; ValueData: """{app}\{#AppExe}"" --tray"; Tasks: startup; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; ValueName: "ControllerBattery"; ValueType: none; Tasks: startup; Flags: dontcreatekey deletevalue
; The app can also add the entry later, so uninstalling always removes it.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "ControllerBattery"; ValueType: none; Flags: dontcreatekey uninsdeletevalue

[Run]
Filename: "{app}\{#AppExe}"; Description: "Open {#AppName}"; Flags: nowait postinstall skipifsilent
