#ifndef PublishDir
  #error PublishDir must point to a fresh self-contained publish directory.
#endif
#ifndef OutputDir
  #error OutputDir must be supplied by Build-Installer.ps1.
#endif
#ifndef AppVersion
  #error AppVersion must be supplied by Build-Installer.ps1.
#endif

[Setup]
; Keep this ID stable so subsequent installers upgrade the same installation.
AppId={{B63F13E2-D431-4A15-8D54-9674CBCA1A6C}
AppName=WinLaunch
AppVersion={#AppVersion}
AppPublisher=WinLaunch
DefaultDirName={localappdata}\Programs\WinLaunch
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.19041
WizardStyle=modern
SetupIconFile=..\src\WinLaunch\Assets\WinLaunch.ico
UninstallDisplayIcon={app}\WinLaunch.exe
OutputDir={#OutputDir}
OutputBaseFilename=WinLaunch-{#AppVersion}-win-x64-Setup
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
CloseApplicationsFilter=WinLaunch.exe
RestartApplications=no
SetupLogging=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; Only build output is packaged. User data is never installed or deleted.
Source: "{#PublishDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; Obsolete WPF 0.7.x files only. Never recursively delete the app directory,
; since it may contain portable data or other user-created files.
Type: files; Name: "{app}\HookWindowsKey.dll"
Type: files; Name: "{app}\Update.exe"
Type: files; Name: "{app}\Xceed.Wpf.Toolkit.dll"
Type: files; Name: "{app}\XInputDotNetPure.dll"
Type: files; Name: "{app}\XInputInterface.dll"
Type: files; Name: "{app}\bg-BG\WinLaunch.resources.dll"
Type: files; Name: "{app}\da-DK\WinLaunch.resources.dll"
Type: files; Name: "{app}\de-DE\WinLaunch.resources.dll"
Type: files; Name: "{app}\en-US\WinLaunch.resources.dll"
Type: files; Name: "{app}\es-ES\WinLaunch.resources.dll"
Type: files; Name: "{app}\fr-FR\WinLaunch.resources.dll"
Type: files; Name: "{app}\he-IL\WinLaunch.resources.dll"
Type: files; Name: "{app}\hu-HU\WinLaunch.resources.dll"
Type: files; Name: "{app}\id-ID\WinLaunch.resources.dll"
Type: files; Name: "{app}\it-IT\WinLaunch.resources.dll"
Type: files; Name: "{app}\ja-JP\WinLaunch.resources.dll"
Type: files; Name: "{app}\pl-PL\WinLaunch.resources.dll"
Type: files; Name: "{app}\pt-BR\WinLaunch.resources.dll"
Type: files; Name: "{app}\ru-RU\WinLaunch.resources.dll"
Type: files; Name: "{app}\tr-TR\WinLaunch.resources.dll"
Type: files; Name: "{app}\uk-UA\WinLaunch.resources.dll"
Type: files; Name: "{app}\zh-CN\WinLaunch.resources.dll"
Type: dirifempty; Name: "{app}\bg-BG"
Type: dirifempty; Name: "{app}\da-DK"
Type: dirifempty; Name: "{app}\de-DE"
Type: dirifempty; Name: "{app}\en-US"
Type: dirifempty; Name: "{app}\es-ES"
Type: dirifempty; Name: "{app}\fr-FR"
Type: dirifempty; Name: "{app}\he-IL"
Type: dirifempty; Name: "{app}\hu-HU"
Type: dirifempty; Name: "{app}\id-ID"
Type: dirifempty; Name: "{app}\it-IT"
Type: dirifempty; Name: "{app}\ja-JP"
Type: dirifempty; Name: "{app}\pl-PL"
Type: dirifempty; Name: "{app}\pt-BR"
Type: dirifempty; Name: "{app}\ru-RU"
Type: dirifempty; Name: "{app}\tr-TR"
Type: dirifempty; Name: "{app}\uk-UA"
Type: dirifempty; Name: "{app}\zh-CN"

[Icons]
Name: "{userprograms}\WinLaunch"; Filename: "{app}\WinLaunch.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\WinLaunch"; Filename: "{app}\WinLaunch.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\App Paths\WinLaunch.exe"; ValueType: string; ValueName: ""; ValueData: "{app}\WinLaunch.exe"; Flags: uninsdeletekey
; Preserve the user's existing autostart choice, updating the executable path.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "WinLaunch"; ValueData: """{app}\WinLaunch.exe"" -hide"; Check: AutostartEnabled

[Run]
Filename: "{app}\WinLaunch.exe"; Description: "{cm:LaunchProgram,WinLaunch}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

function AutostartEnabled: Boolean;
begin
  Result := RegValueExists(HKCU, RunKey, 'WinLaunch') or
    FileExists(ExpandConstant('{userstartup}\WinLaunch.lnk'));
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  // The old release also used a Startup shortcut. The Run entry above preserves
  // that choice; remove the duplicate only after installation succeeds.
  if CurStep = ssPostInstall then
    DeleteFile(ExpandConstant('{userstartup}\WinLaunch.lnk'));
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
begin
  if CurUninstallStep = usUninstall then
    if RegQueryStringValue(HKCU, RunKey, 'WinLaunch', Command) then
      if CompareText(Command, '"' + ExpandConstant('{app}\WinLaunch.exe') + '" -hide') = 0 then
        RegDeleteValue(HKCU, RunKey, 'WinLaunch');
end;
