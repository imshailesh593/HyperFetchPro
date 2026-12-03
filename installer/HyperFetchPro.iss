; Inno Setup script. Build with scripts\build-package.ps1 (it publishes first, then runs ISCC),
; or by hand:  ISCC /DAppVersion=0.1.0 installer\HyperFetchPro.iss   (needs dist\HyperFetchPro to exist)
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif

[Setup]
AppId={{6F1C2B8E-5D0A-4C7B-9E43-1A2D7C9B5F10}
AppName=HyperFetch Pro
AppVersion={#AppVersion}
AppPublisher=HyperFetch Pro
DefaultDirName={autopf}\HyperFetch Pro
DefaultGroupName=HyperFetch Pro
; Installs for the current user by default (no administrator needed); the user may choose all users.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=HyperFetchPro-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\apps\windows\DownloadManager\Assets\app.ico
UninstallDisplayName=HyperFetch Pro
UninstallDisplayIcon={app}\DownloadManager.exe
CloseApplications=yes
; Only ask Windows' Restart Manager about the app itself. Its bundled Node engine has no window to close, so Restart
; Manager reports it as "could not be shut down" and a silent install gives up. The engine quits by itself when the
; app does, and PrepareToInstall below stops it if it does not.
CloseApplicationsFilter=DownloadManager.exe
DisableProgramGroupPage=yes

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; Flags: unchecked
Name: "browser"; Description: "Set up browser integration for Chrome, Edge, Brave and Firefox (current user)"
Name: "autostart"; Description: "Start HyperFetch Pro minimized when I sign in to Windows (needed for the browser to hand downloads over)"

[Registry]
; Per-user autostart (no administrator needed); removed again on uninstall.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "HyperFetch Pro"; \
  ValueData: """{app}\DownloadManager.exe"" --minimized"; Flags: uninsdeletevalue; Tasks: autostart

[Files]
Source: "..\dist\HyperFetchPro\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion

[Icons]
Name: "{autoprograms}\HyperFetch Pro"; Filename: "{app}\DownloadManager.exe"
Name: "{autodesktop}\HyperFetch Pro"; Filename: "{app}\DownloadManager.exe"; Tasks: desktopicon

[Run]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\integration\install-native-host.ps1"""; \
  Flags: runhidden; Tasks: browser; StatusMsg: "Registering browser integration..."
Filename: "{app}\DownloadManager.exe"; Description: "Start HyperFetch Pro"; Flags: nowait postinstall skipifsilent
Filename: "{app}\integration\extension"; Description: "Open the browser extension folder (load it as an unpacked extension)"; \
  Flags: shellexec postinstall skipifsilent unchecked

[UninstallRun]
; The app keeps running in the tray when its window is closed, so stop it and its engine before the files are removed.
Filename: "{app}\DownloadManager.exe"; Parameters: "--quit"; Flags: runhidden waituntilterminated skipifdoesntexist; RunOnceId: "QuitApp"; Check: AppUnderstandsQuit
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -Command ""for ($i = 0; $i -lt 20; $i++) {{ $p = Get-Process DownloadManager,node -ErrorAction SilentlyContinue | Where-Object {{ $_.Path -like '{app}\*' }}; if (-not $p) {{ break }}; Start-Sleep -Milliseconds 500 }}; $p | Stop-Process -Force"""; \
  Flags: runhidden; RunOnceId: "StopApp"
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\integration\install-native-host.ps1"" -Uninstall"; \
  Flags: runhidden; RunOnceId: "UnregisterBrowserHost"

; Downloads, the download list and settings live in %APPDATA%\DownloadManager and are kept on uninstall.

[Code]
// Copies from 0.5.1 on understand --quit (ask the running copy to exit); older ones would start up as a second app.
function AppUnderstandsQuit(): Boolean;
var
  MS, LS: Cardinal;
begin
  Result := FileExists(ExpandConstant('{app}\DownloadManager.exe')) and
    GetVersionNumbers(ExpandConstant('{app}\DownloadManager.exe'), MS, LS) and
    ((MS > $00000005) or ((MS = $00000005) and ((LS shr 16) >= 1)));
end;

// Setup has asked the app to close (Restart Manager). Give its engine a few seconds to finish on its own, then stop
// anything of ours still running from the install folder, so no file is in use when the new ones are copied.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
  Exe, Cmd: String;
begin
  // Ask the running copy to quit properly first (it saves its downloads' progress), then wait for it below. An older
  // copy cannot be asked, so it is just stopped below.
  Exe := ExpandConstant('{app}\DownloadManager.exe');
  if AppUnderstandsQuit() then
    Exec(Exe, '--quit', '', SW_HIDE, ewNoWait, ResultCode);
  Cmd := '-NoProfile -ExecutionPolicy Bypass -Command "$d = ''' + ExpandConstant('{app}') + '\'';' +
    ' for ($i = 0; $i -lt 20; $i++) { $p = Get-Process DownloadManager,node -ErrorAction SilentlyContinue | Where-Object { $_.Path -like ($d + ''*'') };' +
    ' if (-not $p) { break }; Start-Sleep -Milliseconds 500 }; $p | Stop-Process -Force"';
  Exec('powershell.exe', Cmd, '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := '';
end;
