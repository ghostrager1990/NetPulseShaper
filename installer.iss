; NetPulseShaper Inno Setup Script
#define MyAppName "NetPulseShaper"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Stanorius"
#define MyAppURL "https://github.com/ghostrager1990"
#define MyAppExeName "NetPulseShaper.exe"

[Setup]
AppId={{D37B4C89-E815-4F1A-93B4-2E6F5290A811}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
OutputDir=.\installer_output
OutputBaseFilename=NetPulseShaper_Setup_v{#MyAppVersion}
SetupIconFile=NetPulseShaper.UI\Assets\app_icon.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no

; License and Information Documents
LicenseFile=LICENSE
InfoBeforeFile=README.md

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "autostart"; Description: "Launch NetPulseShaper on Windows startup"; GroupDescription: "Startup Settings:"; Flags: unchecked

[Files]
; Copy all published runtime binaries, localization directories, and driver files
Source: "publish\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
; Include license and docs in the installed root directory
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
; Optional Windows auto-start on boot task
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#MyAppName}"; ValueData: """{app}\{#MyAppExeName}"" --minimized"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent runascurrentuser

[Code]
procedure RunCmd(Command: String; Params: String);
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant(Command), Params, '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

procedure CleanupNetworkHooks();
begin
  // Stop and remove any residual WinDivert kernel services
  RunCmd('{sys}\sc.exe', 'stop windivert');
  RunCmd('{sys}\sc.exe', 'delete windivert');
  RunCmd('{sys}\sc.exe', 'stop windivert1.4');
  RunCmd('{sys}\sc.exe', 'delete windivert1.4');

  // Purge any orphan netsh firewall rules created during runtime sessions
  RunCmd('{sys}\netsh.exe', 'advfirewall firewall delete rule name="NetPulseShaper_Rule_*"');
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
  begin
    // Clean prior driver states before extracting new binaries
    CleanupNetworkHooks();
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    // Terminate any active NetPulseShaper processes before file removal
    RunCmd('{sys}\taskkill.exe', '/F /IM {#MyAppExeName}');
    
    // Purge driver hooks and firewall rules on uninstall
    CleanupNetworkHooks();
  end;
end;