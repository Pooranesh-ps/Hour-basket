; Builds HourBasket-Setup.exe with Inno Setup 6. Installs for the current user, without administrator rights.
; Run scripts\build-installer.ps1, which fills dist\app first.

#ifndef Version
  #define Version "0.1.0"
#endif

[Setup]
AppId={{8C0B0F0E-5D0B-4C51-9D2B-6D6E4E2F7A31}
AppName=HourBasket
AppVersion={#Version}
AppVerName=HourBasket {#Version}
AppPublisher=Pooranesh-ps
VersionInfoVersion={#Version}
DefaultDirName={localappdata}\Programs\HourBasket
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\dist\installer
OutputBaseFilename=HourBasket-Setup-{#Version}
SetupIconFile=..\assets\HourBasket.ico
UninstallDisplayIcon={app}\HourBasket.exe
UninstallDisplayName=HourBasket
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
LicenseFile=..\LICENSE
CloseApplications=no

[Tasks]
; Offered once. An update must not turn it on again for someone who turned it off in Settings.
Name: startup; Description: "Start tracking when I sign in to Windows"; Check: IsNewInstallation
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked

[InstallDelete]
; Files of an older version that this one no longer has.
Type: filesandordirs; Name: "{app}\extensions"
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\*.json"
; From when HourBasket was called TimeTrace.
Type: files; Name: "{app}\TimeTrace*"
Type: files; Name: "{userprograms}\TimeTrace.lnk"
Type: files; Name: "{userdesktop}\TimeTrace.lnk"

[Files]
Source: "..\dist\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\HourBasket"; Filename: "{app}\HourBasket.exe"
Name: "{userdesktop}\HourBasket"; Filename: "{app}\HourBasket.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Google\Chrome\NativeMessagingHosts\com.hourbasket.host"; ValueType: string; ValueData: "{app}\native-host-chromium.json"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Microsoft\Edge\NativeMessagingHosts\com.hourbasket.host"; ValueType: string; ValueData: "{app}\native-host-chromium.json"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\BraveSoftware\Brave-Browser\NativeMessagingHosts\com.hourbasket.host"; ValueType: string; ValueData: "{app}\native-host-chromium.json"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Chromium\NativeMessagingHosts\com.hourbasket.host"; ValueType: string; ValueData: "{app}\native-host-chromium.json"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Mozilla\NativeMessagingHosts\com.hourbasket.host"; ValueType: string; ValueData: "{app}\native-host-firefox.json"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "HourBasket"; ValueData: """{app}\HourBasket.Tracker.exe"""; Tasks: startup; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "HourBasket"; ValueData: """{app}\HourBasket.Tracker.exe"""; Check: StartedAtSignIn
; Turned on later from Settings.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "HourBasket"; Flags: uninsdeletevalue

[Run]
; An update must not leave tracking off until the next sign-in.
Filename: "{app}\HourBasket.Tracker.exe"; Flags: nowait; Check: WasTracking
Filename: "{app}\HourBasket.exe"; Description: "Open HourBasket"; Flags: nowait postinstall skipifsilent

[Code]
const
  TrackerCommand = '--quit';
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

var
  TrackerWasRunning: Boolean;
  EarlierStartedAtSignIn: Boolean;

function IsNewInstallation: Boolean;
begin
  Result := not RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{8C0B0F0E-5D0B-4C51-9D2B-6D6E4E2F7A31}_is1');
end;

function WasTracking: Boolean;
begin
  Result := TrackerWasRunning;
end;

{ Whether an earlier version, called TimeTrace, started when the user signs in. }
function StartedAtSignIn: Boolean;
begin
  Result := EarlierStartedAtSignIn;
end;

{ Asks a running HourBasket to save and close, so that its files can be replaced. }
procedure CloseHourBasket(Folder, Name: String);
var
  Code: Integer;
begin
  if FileExists(Folder + '\' + Name + '.Tracker.exe') then
  begin
    { The dashboard first, because it starts the tracker when it is missing. }
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im ' + Name + '.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Exec(Folder + '\' + Name + '.Tracker.exe', TrackerCommand, '', SW_HIDE, ewWaitUntilTerminated, Code);
    Log(Format('The tracker was asked to close: %d', [Code]));
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im ' + Name + '.BrowserHost.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Sleep(500);
  end;
end;

function IsRunning(Tracker: String): Boolean;
var
  Code: Integer;
begin
  Result := Exec(ExpandConstant('{cmd}'), '/c tasklist /fi "imagename eq ' + Tracker + '" | find /i "' + Tracker + '"', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  TrackerWasRunning :=
    (FileExists(ExpandConstant('{app}\HourBasket.Tracker.exe')) and IsRunning('HourBasket.Tracker.exe')) or
    (FileExists(ExpandConstant('{app}\TimeTrace.Tracker.exe')) and IsRunning('TimeTrace.Tracker.exe'));
  EarlierStartedAtSignIn := RegValueExists(HKCU, RunKey, 'TimeTrace');
  CloseHourBasket(ExpandConstant('{app}'), 'HourBasket');
  CloseHourBasket(ExpandConstant('{app}'), 'TimeTrace');
  Result := '';
end;

procedure RemoveEarlierHost(Browser: String);
begin
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\' + Browser + '\NativeMessagingHosts\com.timetrace.host');
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    RegDeleteValue(HKCU, RunKey, 'TimeTrace');
    RemoveEarlierHost('Google\Chrome');
    RemoveEarlierHost('Microsoft\Edge');
    RemoveEarlierHost('BraveSoftware\Brave-Browser');
    RemoveEarlierHost('Chromium');
    RemoveEarlierHost('Mozilla');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Data: String;
begin
  if CurUninstallStep = usUninstall then
    CloseHourBasket(ExpandConstant('{app}'), 'HourBasket');

  { The history belongs to the user, so it stays unless they say otherwise. }
  if CurUninstallStep = usPostUninstall then
  begin
    Data := ExpandConstant('{localappdata}\HourBasket');
    if DirExists(Data) and not UninstallSilent then
      if MsgBox('Also delete your recorded activity?' + #13#10 + Data, mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(Data, True, True, True);
  end;
end;
