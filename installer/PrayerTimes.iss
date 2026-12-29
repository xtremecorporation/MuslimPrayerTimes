; ============================================================================
;  Muslim Prayer Times — Inno Setup classic installer (front) + Velopack (inside)
;
;  Flow: the classic Inno wizard (welcome -> agreement -> location -> shortcuts
;  -> progress -> finish) collects the choices, then silently runs the embedded
;  Velopack Setup.exe into the chosen folder. Velopack owns the installed layout
;  (<dir>\current\<exe> + Update.exe) so in-app delta auto-update works, while
;  Inno owns the wizard, shortcuts and the uninstaller entry.
;
;  Build: installer\pack-velopack.ps1 publishes the app, packs it with Velopack
;  (producing payload\MuslimPrayerTimes-Setup.exe) and compiles this script.
;  Version is passed in:  ISCC /DAppVersion=1.0.0 PrayerTimes.iss
; ============================================================================

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef VelopackSetup
  #define VelopackSetup "payload\MuslimPrayerTimes-Setup.exe"
#endif

#define AppName "Muslim Prayer Times"
#define AppPublisher "X-TREME CORPORATION"
#define AppExeName "PrayerTimes.App.exe"
#define AppUrl "https://xtcorp.pro.bd"
; Thank-you page opened after uninstall. Mirrors AppInfo.UninstallThankYouUrl;
; the page itself is built on the website later (docs/uninstall.md).
#define UninstallThankYouUrl "https://xtcorp.pro.bd/muslim-prayer-times/thank-you"

[Setup]
; Stable AppId — never change after first release (uninstaller identity).
AppId={{8F3B2C4E-7A1D-4E5F-9C2B-1D6A8E4F5B70}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}
AppUpdatesURL={#AppUrl}
DefaultDirName={localappdata}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
LicenseFile=license.txt
; Per-user install (Velopack layout): no admin prompt, auto-update without UAC.
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
SetupIconFile=..\src\App\Assets\AppIcon.ico
UninstallDisplayIcon={app}\current\{#AppExeName}
UninstallDisplayName={#AppName}
Compression=lzma2/ultra64
SolidCompression=yes
OutputDir=output
OutputBaseFilename=MuslimPrayerTimes-{#AppVersion}-Setup
VersionInfoVersion={#AppVersion}
VersionInfoCompany={#AppPublisher}
VersionInfoDescription={#AppName} Setup
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"
Name: "startmenuicon"; Description: "Create a &Start Menu shortcut"; GroupDescription: "Shortcuts:"; Flags: checkedonce
Name: "autostart"; Description: "Start automatically when Windows starts"; GroupDescription: "Startup:"

[Files]
; The Velopack bootstrapper is extracted to a temp folder and run silently;
; it lays down current\ + Update.exe and registers Velopack's own metadata.
Source: "{#VelopackSetup}"; DestDir: "{tmp}"; Flags: deleteafterinstall ignoreversion

[Registry]
; Optional auto-start (same Run key the app itself manages).
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; \
  ValueType: string; ValueName: "PrayerTimes"; \
  ValueData: """{app}\current\{#AppExeName}"" --tray"; \
  Flags: uninsdeletevalue; Tasks: autostart

[Icons]
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\current\{#AppExeName}"; \
  IconFilename: "{app}\current\{#AppExeName}"; Tasks: desktopicon
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\current\{#AppExeName}"; \
  IconFilename: "{app}\current\{#AppExeName}"; Tasks: startmenuicon
Name: "{autoprograms}\Uninstall {#AppName}"; Filename: "{uninstallexe}"; Tasks: startmenuicon

[Run]
; 1) Velopack silent install into the folder chosen in the wizard.
Filename: "{tmp}\MuslimPrayerTimes-Setup.exe"; \
  Parameters: "--silent --installto ""{app}"""; \
  StatusMsg: "Installing {#AppName}..."; Flags: runhidden waituntilterminated
; 3) Finish page: launch the app (tray + first-run setup wizard).
Filename: "{app}\current\{#AppExeName}"; \
  Description: "Launch {#AppName}"; Flags: nowait postinstall skipifsilent unchecked

[UninstallRun]
; Velopack removes its layout + its own uninstall entry; Inno then cleans up
; shortcuts/registry below. Settings removal is asked in code (tick option).
Filename: "{app}\Update.exe"; Parameters: "--uninstall -s"; \
  Flags: runhidden waituntilterminated skipifdoesntexist; RunOnceId: "VelopackUninstall"
Filename: "{sys}\reg.exe"; \
  Parameters: "delete ""HKCU\Software\Microsoft\Windows\CurrentVersion\Run"" /v PrayerTimes /f"; \
  Flags: runhidden waituntilterminated; RunOnceId: "RemoveAutoStart"

[UninstallDelete]
Type: files; Name: "{autodesktop}\{#AppName}.lnk"
Type: files; Name: "{autoprograms}\{#AppName}.lnk"
Type: files; Name: "{autoprograms}\Uninstall {#AppName}.lnk"
Type: dirifempty; Name: "{app}"

[Code]
var
  RemoveSettingsCheckBox: TNewCheckBox;
  UninstallCompleted: Boolean;

{ --- Uninstaller: branded farewell screen (app theme, not basic Inno) --- }
function InitializeUninstall(): Boolean;
var
  Form: TSetupForm;
  HeaderPanel: TPanel;
  TitleLabel, SubtitleLabel, InfoLabel, FooterLabel: TNewStaticText;
  UninstallButton, CancelButton: TNewButton;
begin
  Result := True;
  UninstallCompleted := False;
  if UninstallSilent then
    Exit;
  Form := CreateCustomForm(520, 360, True, True);
  try
    Form.Caption := 'Uninstall {#AppName}';
    Form.Color := clWhite;

    { Brand-green header band, like the app's hero card. }
    HeaderPanel := TPanel.Create(Form);
    HeaderPanel.Parent := Form;
    HeaderPanel.Left := 0;
    HeaderPanel.Top := 0;
    HeaderPanel.Width := ScaleX(520);
    HeaderPanel.Height := ScaleY(96);
    HeaderPanel.Color := $003F5C0D; { #0D5C3F brand green }
    HeaderPanel.BevelOuter := bvNone;

    TitleLabel := TNewStaticText.Create(Form);
    TitleLabel.Parent := HeaderPanel;
    TitleLabel.Left := ScaleX(28);
    TitleLabel.Top := ScaleY(22);
    TitleLabel.Width := ScaleX(464);
    TitleLabel.Font.Size := 16;
    TitleLabel.Font.Style := [fsBold];
    TitleLabel.Font.Color := clWhite;
    TitleLabel.Caption := 'Thank you for using {#AppName}';

    SubtitleLabel := TNewStaticText.Create(Form);
    SubtitleLabel.Parent := HeaderPanel;
    SubtitleLabel.Left := ScaleX(28);
    SubtitleLabel.Top := ScaleY(56);
    SubtitleLabel.Width := ScaleX(464);
    SubtitleLabel.Font.Size := 10;
    SubtitleLabel.Font.Color := $006DC5E8; { #E8C56D brand gold }
    SubtitleLabel.Caption := 'Made with love in Bangladesh - {#AppPublisher}';

    InfoLabel := TNewStaticText.Create(Form);
    InfoLabel.Parent := Form;
    InfoLabel.Left := ScaleX(28);
    InfoLabel.Top := ScaleY(120);
    InfoLabel.Width := ScaleX(464);
    InfoLabel.Height := ScaleY(72);
    InfoLabel.WordWrap := True;
    InfoLabel.Font.Size := 10;
    InfoLabel.Caption :=
      'This will remove {#AppName} from your computer.' + #13#10 + #13#10 +
      'Your settings, downloaded sounds and saved recitations are kept by ' +
      'default, so a reinstall picks up exactly where you left off. ' +
      'Tick the box below only if you want everything removed.';

    RemoveSettingsCheckBox := TNewCheckBox.Create(Form);
    RemoveSettingsCheckBox.Parent := Form;
    RemoveSettingsCheckBox.Left := ScaleX(28);
    RemoveSettingsCheckBox.Top := ScaleY(204);
    RemoveSettingsCheckBox.Width := ScaleX(464);
    RemoveSettingsCheckBox.Font.Size := 10;
    RemoveSettingsCheckBox.Caption :=
      'Also remove my settings, downloaded sounds and saved recitations';
    RemoveSettingsCheckBox.Checked := False;

    FooterLabel := TNewStaticText.Create(Form);
    FooterLabel.Parent := Form;
    FooterLabel.Left := ScaleX(28);
    FooterLabel.Top := ScaleY(244);
    FooterLabel.Width := ScaleX(464);
    FooterLabel.Font.Size := 9;
    FooterLabel.Font.Color := clGray;
    FooterLabel.Caption :=
      'We hope to see you again. May your prayers be accepted.';

    UninstallButton := TNewButton.Create(Form);
    UninstallButton.Parent := Form;
    UninstallButton.Caption := 'Uninstall';
    UninstallButton.ModalResult := mrOk;
    UninstallButton.Left := ScaleX(312);
    UninstallButton.Top := ScaleY(296);
    UninstallButton.Width := ScaleX(96);
    UninstallButton.Height := ScaleY(34);
    UninstallButton.Default := True;

    CancelButton := TNewButton.Create(Form);
    CancelButton.Parent := Form;
    CancelButton.Caption := 'Keep the app';
    CancelButton.ModalResult := mrCancel;
    CancelButton.Left := ScaleX(416);
    CancelButton.Top := ScaleY(296);
    CancelButton.Width := ScaleX(76);
    CancelButton.Height := ScaleY(34);
    CancelButton.Cancel := True;

    Result := (Form.ShowModal = mrOk);
    if Result and RemoveSettingsCheckBox.Checked then
      SaveStringToFile(ExpandConstant('{tmp}\prayertimes-remove-settings.flag'),
        '1', False);
  finally
    Form.Free;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  UserDataDir: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    UninstallCompleted := True;
    if FileExists(ExpandConstant('{tmp}\prayertimes-remove-settings.flag')) then
    begin
      UserDataDir := ExpandConstant('{localappdata}\PrayerTimes');
      DelTree(UserDataDir, True, True, True);
      DeleteFile(ExpandConstant('{tmp}\prayertimes-remove-settings.flag'));
    end;
  end;
end;

{ After a successful interactive uninstall, open the thank-you page.
  The page is built on the website later; the link is reserved now
  (AppInfo.UninstallThankYouUrl / docs/uninstall.md). }
procedure DeinitializeUninstall();
var
  ErrorCode: Integer;
begin
  if UninstallCompleted and (not UninstallSilent) then
    ShellExec('open', '{#UninstallThankYouUrl}', '', '', SW_SHOWNORMAL,
      ewNoWait, ErrorCode);
end;
