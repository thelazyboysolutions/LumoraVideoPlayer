; Lumora Video Player - Inno Setup installer script
;
; Packages the self-contained folder publish in windows\dist (produced by
; .github/workflows/windows-ci.yml or by `dotnet publish ... -o windows\dist`).
;
; Build locally with:
;   "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" windows\installer\LumoraVideoPlayer.iss

#ifndef ReleaseTag
  #define ReleaseTag "v1.0"
#endif
#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif

#define MyAppName "Lumora Video Player"
#define MyAppPublisher "Lumora"
#define MyAppURL "https://github.com/thelazyboysolutions/LumoraVideoPlayer"
#define MyAppExeName "LumoraVideoPlayer.exe"

[Setup]
; A stable AppId keeps upgrades and the uninstall entry tied to the same app.
AppId={{A29960E8-3CEF-4CA1-8909-0175D9ADECA1}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
; Per-user install (no administrator prompt): %LocalAppData%\Programs\Lumora Video Player.
DefaultDirName={localappdata}\Programs\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=out
OutputBaseFilename=LumoraVideoPlayer-Setup-{#ReleaseTag}-win-x64
SetupIconFile=..\src\LumoraVideoPlayer\Assets\AppIcon.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#MyAppVersion}
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription=Lumora Video Player Setup

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\dist\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
