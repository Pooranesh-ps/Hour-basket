; Builds TimeTrace-Setup.exe with Inno Setup 6. Installs for the current user, without administrator rights.
; Run scripts\build-installer.ps1, which fills dist\app first.

#ifndef Version
  #define Version "0.1.0"
#endif

[Setup]
AppId={{8C0B0F0E-5D0B-4C51-9D2B-6D6E4E2F7A31}
AppName=TimeTrace
AppVersion={#Version}
AppVerName=TimeTrace {#Version}
AppPublisher=Pooranesh-ps
VersionInfoVersion={#Version}
DefaultDirName={localappdata}\Programs\TimeTrace
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\dist\installer
OutputBaseFilename=TimeTrace-Setup-{#Version}
SetupIconFile=..\assets\TimeTrace.ico
UninstallDisplayIcon={app}\TimeTrace.exe
UninstallDisplayName=TimeTrace
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
LicenseFile=..\LICENSE
CloseApplications=no

[Tasks]
Name: startup; Description: "Start tracking when I sign in to Windows"
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked

[InstallDelete]
; Files of an older version that this one no longer has.
Type: filesandordirs; Name: "{app}\extensions"
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\*.json"

[Files]
Source: "..\dist\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\TimeTrace"; Filename: "{app}\TimeTrace.exe"
Name: "{userdesktop}\TimeTrace"; Filename: "{app}\TimeTrace.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Google\Chrome\NativeMessagingHosts\com.timetrace.host"; ValueType: string; ValueData: "{app}\native-host-chromium.json"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Microsoft\Edge\NativeMessagingHosts\com.timetrace.host"; ValueType: string; ValueData: "{app}\native-host-chromium.json"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\BraveSoftware\Brave-Browser\NativeMessagingHosts\com.timetrace.host"; ValueType: string; ValueData: "{app}\native-host-chromium.json"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Chromium\NativeMessagingHosts\com.timetrace.host"; ValueType: string; ValueData: "{app}\native-host-chromium.json"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Mozilla\NativeMessagingHosts\com.timetrace.host"; ValueType: string; ValueData: "{app}\native-host-firefox.json"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "TimeTrace"; ValueData: """{app}\TimeTrace.Tracker.exe"""; Tasks: startup; Flags: uninsdeletevalue
; Turned on later from Settings.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "TimeTrace"; Flags: uninsdeletevalue

[Run]
; An update must not leave tracking off until the next sign-in.
Filename: "{app}\TimeTrace.Tracker.exe"; Flags: nowait; Check: WasTracking
Filename: "{app}\TimeTrace.exe"; Description: "Open TimeTrace"; Flags: nowait postinstall skipifsilent

[Code]
const
  TrackerCommand = '--quit';

var
  TrackerWasRunning: Boolean;

function WasTracking: Boolean;
begin
  Result := TrackerWasRunning;
end;

{ Asks a running TimeTrace to save and close, so that its files can be replaced. }
procedure CloseTimeTrace(Folder: String);
var
  Code: Integer;
begin
  if FileExists(Folder + '\TimeTrace.Tracker.exe') then
  begin
    { The dashboard first, because it starts the tracker when it is missing. }
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im TimeTrace.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Exec(Folder + '\TimeTrace.Tracker.exe', TrackerCommand, '', SW_HIDE, ewWaitUntilTerminated, Code);
    Log(Format('The tracker was asked to close: %d', [Code]));
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im TimeTrace.BrowserHost.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Sleep(500);
  end;
end;

function IsTrackerRunning: Boolean;
var
  Code: Integer;
begin
  Result := Exec(ExpandConstant('{cmd}'), '/c tasklist /fi "imagename eq TimeTrace.Tracker.exe" | find /i "TimeTrace.Tracker.exe"', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  TrackerWasRunning := FileExists(ExpandConstant('{app}\TimeTrace.Tracker.exe')) and IsTrackerRunning;
  CloseTimeTrace(ExpandConstant('{app}'));
  Result := '';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Data: String;
begin
  if CurUninstallStep = usUninstall then
    CloseTimeTrace(ExpandConstant('{app}'));

  { The history belongs to the user, so it stays unless they say otherwise. }
  if CurUninstallStep = usPostUninstall then
  begin
    Data := ExpandConstant('{localappdata}\TimeTrace');
    if DirExists(Data) and not UninstallSilent then
      if MsgBox('Also delete your recorded activity?' + #13#10 + Data, mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(Data, True, True, True);
  end;
end;
