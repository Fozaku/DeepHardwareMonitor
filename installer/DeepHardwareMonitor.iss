; Inno Setup script for Deep Hardware Monitor.
; Build the publish output first: powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
; Then compile this file with Inno Setup 6+ (ISCC.exe installer\DeepHardwareMonitor.iss).
; Signing is done by scripts\publish.ps1 before the installer is compiled.

#define MyAppName "Deep Hardware Monitor"
#define MyAppVersion "0.1.0"
#define MyAppPublisher "Deep Hardware Monitor"
#define MyAppExeName "DeepHardwareMonitor.exe"

[Setup]
AppId={{6F2D2E4C-3B55-4B83-9C6E-4C6D7D4D8E10}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\Deep Hardware Monitor
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=..\artifacts\installer
OutputBaseFilename=DeepHardwareMonitor-Setup-{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
UninstallDisplayIcon={app}\{#MyAppExeName}
SetupIconFile=..\assets\dhm-logo.ico

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "..\artifacts\publish\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\artifacts\publish\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\artifacts\publish\README.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent
