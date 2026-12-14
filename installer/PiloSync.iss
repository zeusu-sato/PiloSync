; PiloSync per-user installer (Inno Setup 6).
; Build: ISCC /DTag=v2026.1117b /DNumericVersion=2026.1117.0.0 /DPackageDir=<folder with the three files> /O<output folder> PiloSync.iss
; The installed layout must stay PiloSync.exe, pilosync-cli.exe and LICENSE directly in {app}:
; the tray updater (UpdateInstaller) swaps exactly these files and keeps the old ones in {app}\previous.
#ifndef Tag
  #error Define Tag, for example /DTag=v2026.1117b
#endif
#ifndef NumericVersion
  #error Define NumericVersion, for example /DNumericVersion=2026.1117.0.0
#endif
#ifndef PackageDir
  #error Define PackageDir, the folder with PiloSync.exe, pilosync-cli.exe and LICENSE
#endif
[Setup]
AppId={{6F2B9C41-3E7A-4D58-9B1C-2A7E5D0F8C34}
AppName=PiloSync
AppVersion={#Tag}
AppVerName=PiloSync {#Tag}
AppPublisherURL=https://github.com/zeusu-sato/PiloSync/
AppSupportURL=https://github.com/zeusu-sato/PiloSync/
AppUpdatesURL=https://github.com/zeusu-sato/PiloSync/releases/
VersionInfoVersion={#NumericVersion}
VersionInfoProductTextVersion={#Tag}
VersionInfoDescription=PiloSync Setup
VersionInfoProductName=PiloSync
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\PiloSync
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableWelcomePage=yes
DisableReadyPage=no
DisableFinishedPage=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputBaseFilename=PiloSync-Setup-{#Tag}
SetupIconFile=..\src\PiloSync.Cli\PiloSync.ico
UninstallDisplayIcon={app}\PiloSync.exe
UninstallDisplayName=PiloSync
CreateUninstallRegKey=not IsTestMode
; The release check scans the setup image only; the packaged files are checked after a real install on the runner.
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
RestartApplications=no
ShowLanguageDialog=no
LanguageDetectionMethod=uilanguage
[Languages]
; The first entry is used when the Windows display language matches neither.
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
[Messages]
english.SetupWindowTitle=Setup - PiloSync {#Tag}
japanese.SetupWindowTitle=セットアップ - PiloSync {#Tag}
english.ReadyLabel1=Setup is ready to install PiloSync {#Tag}.
english.FinishedLabel=PiloSync is installed. Use it from the PiloSync icon under ^ on the taskbar.
english.FinishedLabelNoIcons=PiloSync is installed. Use it from the PiloSync icon under ^ on the taskbar.
english.ConfirmUninstall=Remove PiloSync? Your backups and user data are kept.
japanese.ReadyLabel1=PiloSync {#Tag} をインストールします。
japanese.FinishedLabel=PiloSync のインストールが完了しました。タスクバーの「^」の中にある PiloSync のアイコンから操作できます。
japanese.FinishedLabelNoIcons=PiloSync のインストールが完了しました。タスクバーの「^」の中にある PiloSync のアイコンから操作できます。
japanese.ConfirmUninstall=PiloSync を削除します。バックアップとユーザー情報は残ります。よろしいですか？
[CustomMessages]
english.UsbDriver=Install the Palm USB driver
japanese.UsbDriver=Palm USB ドライバーを導入する
english.UsbDriverInfo=The same ACEECA driver Palm Desktop installs. HotSync Manager can use it too.
japanese.UsbDriverInfo=Palm Desktop と同じ ACEECA のドライバーです。純正 HotSync でも使えます。
english.HotSyncTitle=About HotSync Manager
english.HotSyncPoints=- HotSync Manager remains installed%n%n- Only automatic startup is disabled%n%n- Restore anytime from the tray menu: Switch back to HotSync Manager
japanese.HotSyncTitle=純正 HotSync について
japanese.HotSyncPoints=・純正 HotSync はアンインストールしません%n%n・自動起動だけ停止します%n%n・トレイの「純正 HotSync に戻す」でいつでも復元できます
[Files]
Source: "{#PackageDir}\PiloSync.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PackageDir}\pilosync-cli.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PackageDir}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{code:StartMenuDir}\PiloSync"; Filename: "{app}\PiloSync.exe"; WorkingDir: "{app}"
[Run]
Filename: "{app}\pilosync-cli.exe"; Parameters: "install-usb-driver --setup"; WorkingDir: "{app}"; Description: "{cm:UsbDriver}"; Flags: postinstall runhidden waituntilterminated skipifsilent; Check: NeedsUsbDriver
Filename: "{app}\PiloSync.exe"; WorkingDir: "{app}"; Flags: nowait skipifsilent; Check: not IsTestMode
[UninstallDelete]
; Created by the tray updater. Data under %LOCALAPPDATA%\PiloSync and Core\Path is never listed here.
Type: filesandordirs; Name: "{app}\previous"
Type: files; Name: "{app}\installer-test.txt"
[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  TestRunKey = 'Software\PiloSync-InstallerTest\Run';
  TestMarker = 'installer-test.txt';
var
  TestRoot: String;
  HotSyncPage: TWizardPage;
  UsbInfo: TNewStaticText;
{ /PILOSYNCTEST=<folder> is for local checks only: it keeps the real Run value,
  Start menu, uninstall entry and running PiloSync untouched. }
function IsTestMode: Boolean;
begin
  Result := TestRoot <> '';
end;
function NeedsUsbDriver: Boolean;
var
  FindRec: TFindRec;
  Text: AnsiString;
  Directory: String;
begin
  Result := False;
  if IsTestMode then Exit;
  Result := True;
  Directory := ExpandConstant('{win}\INF\');
  if FindFirst(Directory + 'oem*.inf', FindRec) then
  begin
    try
      repeat
        if LoadStringFromFile(Directory + FindRec.Name, Text) and
           (Pos('aceecausbdx64.sys', Lowercase(String(Text))) > 0) then
        begin
          Result := False;
          Exit;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;
function InitializeSetup: Boolean;
begin
  TestRoot := ExpandConstant('{param:PILOSYNCTEST|}');
  Result := True;
end;
function HasHotSyncRun(Root: Integer): Boolean;
var
  Names: TArrayOfString;
  I: Integer;
  Value: String;
begin
  Result := False;
  if RegGetValueNames(Root, RunKey, Names) then
    for I := 0 to GetArrayLength(Names) - 1 do
      if RegQueryStringValue(Root, RunKey, Names[I], Value) and
         (Pos('hotsync.exe', Lowercase(Value)) > 0) then
      begin
        Result := True;
        Exit;
      end;
end;
function HasHotSyncShortcut(Directory: String): Boolean;
var
  FindRec: TFindRec;
begin
  Result := False;
  if FindFirst(AddBackslash(Directory) + '*.lnk', FindRec) then
  begin
    try
      repeat
        if Pos('hotsync', Lowercase(FindRec.Name)) > 0 then
        begin
          Result := True;
          Exit;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;
procedure InitializeWizard;
var
  LabelText: TNewStaticText;
begin
  UsbInfo := TNewStaticText.Create(WizardForm);
  UsbInfo.Parent := WizardForm.FinishedPage;
  UsbInfo.AutoSize := False;
  UsbInfo.WordWrap := True;
  UsbInfo.Caption := CustomMessage('UsbDriverInfo');
  UsbInfo.Visible := False;
  HotSyncPage := CreateCustomPage(wpSelectDir, CustomMessage('HotSyncTitle'), '');
  LabelText := TNewStaticText.Create(HotSyncPage);
  LabelText.Parent := HotSyncPage.Surface;
  LabelText.AutoSize := False;
  LabelText.WordWrap := True;
  LabelText.SetBounds(0, 0, HotSyncPage.SurfaceWidth, HotSyncPage.SurfaceHeight);
  LabelText.Caption := CustomMessage('HotSyncPoints');
end;
procedure CurPageChanged(CurPageID: Integer);
begin
  UsbInfo.Visible := (CurPageID = wpFinished) and (WizardForm.RunList.Items.Count > 0);
  if UsbInfo.Visible then
  begin
    WizardForm.RunList.Height := WizardForm.RunList.Height - ScaleY(40);
    UsbInfo.SetBounds(WizardForm.RunList.Left, WizardForm.RunList.Top + WizardForm.RunList.Height + ScaleY(4), WizardForm.RunList.Width, ScaleY(36));
  end;
end;
function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := False;
  if PageID = HotSyncPage.ID then
    Result := not (RegKeyExists(HKCU, 'Software\U.S. Robotics\Pilot Desktop\HotSync Manager') or
      HasHotSyncRun(HKCU32) or HasHotSyncRun(HKCU64) or
      HasHotSyncRun(HKLM32) or HasHotSyncRun(HKLM64) or
      HasHotSyncShortcut(ExpandConstant('{userstartup}')) or
      HasHotSyncShortcut(ExpandConstant('{commonstartup}')));
end;
function StartMenuDir(Param: String): String;
begin
  if IsTestMode then
    Result := AddBackslash(TestRoot) + 'StartMenu'
  else
    Result := ExpandConstant('{userprograms}');
end;
function RunCommand: String;
begin
  Result := '"' + ExpandConstant('{app}\PiloSync.exe') + '" tray';
end;
function PointsToApp(Value: String): Boolean;
var
  Text: String;
begin
  Text := Lowercase(Trim(Value));
  Result := (Pos(Lowercase('"' + ExpandConstant('{app}\PiloSync.exe') + '"'), Text) = 1) or
            (Pos(Lowercase('"' + ExpandConstant('{app}\pilosync-cli.exe') + '"'), Text) = 1) or
            (Pos(Lowercase(ExpandConstant('{app}\PiloSync.exe')), Text) = 1) or
            (Pos(Lowercase(ExpandConstant('{app}\pilosync-cli.exe')), Text) = 1);
end;
{ Stops the resident PiloSync of this user, wherever it was started from. }
procedure StopPiloSync;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM pilosync-cli.exe /T', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(1500);
end;
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if not IsTestMode then StopPiloSync;
  Result := '';
end;
{ install-startup disables the stock HotSync auto-start and points Run\PiloSync at the installed PiloSync.exe.
  If it fails, only the Run value is written. }
procedure RegisterStartup;
var
  Code: Integer;
  Value: String;
begin
  if IsTestMode then
  begin
    SaveStringToFile(ExpandConstant('{app}\') + TestMarker, TestRoot, False);
    RegWriteStringValue(HKEY_CURRENT_USER, TestRunKey, 'PiloSync', RunCommand);
    Exit;
  end;
  if not Exec(ExpandConstant('{app}\pilosync-cli.exe'), 'install-startup', ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, Code) then
    Log('install-startup could not start')
  else
    Log('install-startup exit code ' + IntToStr(Code));
  if not RegQueryStringValue(HKEY_CURRENT_USER, RunKey, 'PiloSync', Value) or (CompareText(Trim(Value), RunCommand) <> 0) then
    RegWriteStringValue(HKEY_CURRENT_USER, RunKey, 'PiloSync', RunCommand);
end;
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then RegisterStartup;
end;
function InitializeUninstall: Boolean;
var
  Text: AnsiString;
begin
  TestRoot := '';
  if LoadStringFromFile(ExpandConstant('{app}\') + TestMarker, Text) then TestRoot := Trim(String(Text));
  Result := True;
end;
{ Removes only this installation's auto-start. Backups, accounts and Core\Path are not touched. }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Code: Integer;
  Value: String;
begin
  if CurUninstallStep <> usUninstall then Exit;
  if IsTestMode then
  begin
    if RegQueryStringValue(HKEY_CURRENT_USER, TestRunKey, 'PiloSync', Value) and PointsToApp(Value) then
      RegDeleteValue(HKEY_CURRENT_USER, TestRunKey, 'PiloSync');
    Exit;
  end;
  StopPiloSync;
  if not RegValueExists(HKEY_CURRENT_USER, RunKey, 'PiloSync') or
     (RegQueryStringValue(HKEY_CURRENT_USER, RunKey, 'PiloSync', Value) and PointsToApp(Value)) then
  begin
    { uninstall-startup also restores the stock HotSync auto-start it disabled. }
    Exec(ExpandConstant('{app}\pilosync-cli.exe'), 'uninstall-startup', ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, Code);
    if RegQueryStringValue(HKEY_CURRENT_USER, RunKey, 'PiloSync', Value) and PointsToApp(Value) then
      RegDeleteValue(HKEY_CURRENT_USER, RunKey, 'PiloSync');
  end;
end;
