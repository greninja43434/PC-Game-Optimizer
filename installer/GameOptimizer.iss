; Inno Setup script for Game Optimizer.
; Builds GameOptimizer-Setup-<version>.exe, which installs GameOptimizer.exe into
; Program Files, adds Start Menu and Desktop shortcuts, and registers an uninstaller.
;
; Build (from the repository root, after dotnet publish -o dist):
;   ISCC.exe /DMyAppVersion=1.4.0 /DMyBuild=3 installer\GameOptimizer.iss

#ifndef MyAppVersion
  #define MyAppVersion "1.4.0"
#endif

#ifndef MyBuild
  #define MyBuild "0"
#endif

#define MyAppName "Game Optimizer"
#define MyAppExeName "GameOptimizer.exe"
#define MyAppPublisher "greninja43434"
#define MyAppURL "https://github.com/greninja43434/PC-Game-Optimizer"
#define MyAppId "{{7C4E2A91-3D8B-4F6E-9A1C-5B2D8E4F6A70}"

[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
VersionInfoVersion={#MyAppVersion}.0
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoDescription=Game Optimizer Setup
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=..\installer-out
OutputBaseFilename=GameOptimizer-Setup-{#MyAppVersion}
SetupIconFile=..\src\GameOptimizer.App\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
LicenseFile=..\LICENSE

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: checkedonce

[Files]
Source: "..\dist\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "Game Optimizer - PC game performance tool"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "Game Optimizer - PC game performance tool"; Tasks: desktopicon
Name: "{autoprograms}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"

[Run]
; Creates the "Game Optimizer" scheduled task (highest rights) while Setup is still elevated,
; so every later launch starts without a User Account Control prompt.
Filename: "{app}\{#MyAppExeName}"; Parameters: "--setup-task"; StatusMsg: "Setting up start without a permission prompt..."; Flags: runhidden waituntilterminated
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\cmd.exe"; Parameters: "/c ""{sys}\schtasks.exe"" /Delete /TN ""Game Optimizer"" /F > ""{%TEMP}\go-uninstall-task.log"" 2>&1"; Flags: runhidden waituntilterminated; RunOnceId: "DeleteGameOptimizerStartTask"
