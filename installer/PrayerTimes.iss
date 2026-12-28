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

{ --- Uninstaller tick option: also remove settings & downloaded sounds --- }
function InitializeUninstall(): Boolean;
var
  Form: TSetupForm;
  InfoLabel: TNewStaticText;
  UninstallButton, CancelButton: TNewButton;
begin
  Result := True;
  if UninstallSilent then
    Exit;
  Form := CreateCustomForm(420, 190, True, True);
  try
    Form.Caption := 'Uninstall {#AppName}';

    InfoLabel := TNewStaticText.Create(Form);
    InfoLabel.Parent := Form;
    InfoLabel.Left := ScaleX(20);
    InfoLabel.Top := ScaleY(18);
    InfoLabel.Width := ScaleX(380);
    InfoLabel.Height := ScaleY(56);
    InfoLabel.WordWrap := True;
    InfoLabel.Caption :=
      'This will remove {#AppName} from your computer.' + #13#10 + #13#10 +
      'Your settings and downloaded sounds are kept by default, so a ' +
      'reinstall picks up exactly where you left off.';

    RemoveSettingsCheckBox := TNewCheckBox.Create(Form);
    RemoveSettingsCheckBox.Parent := Form;
    RemoveSettingsCheckBox.Left := ScaleX(20);
    RemoveSettingsCheckBox.Top := ScaleY(96);
    RemoveSettingsCheckBox.Width := ScaleX(380);
    RemoveSettingsCheckBox.Caption :=
      'Also remove my settings, downloaded sounds and language packs';
    RemoveSettingsCheckBox.Checked := False;

    UninstallButton := TNewButton.Create(Form);
    UninstallButton.Parent := Form;
    UninstallButton.Caption := 'Uninstall';
    UninstallButton.ModalResult := mrOk;
    UninstallButton.Left := ScaleX(220);
    UninstallButton.Top := ScaleY(140);
    UninstallButton.Width := ScaleX(90);
    UninstallButton.Height := ScaleY(28);
    UninstallButton.Default := True;

    CancelButton := TNewButton.Create(Form);
    CancelButton.Parent := Form;
    CancelButton.Caption := 'Cancel';
    CancelButton.ModalResult := mrCancel;
    CancelButton.Left := ScaleX(318);
    CancelButton.Top := ScaleY(140);
    CancelButton.Width := ScaleX(82);
    CancelButton.Height := ScaleY(28);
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
    if FileExists(ExpandConstant('{tmp}\prayertimes-remove-settings.flag')) then
    begin
      UserDataDir := ExpandConstant('{localappdata}\PrayerTimes');
      DelTree(UserDataDir, True, True, True);
      DeleteFile(ExpandConstant('{tmp}\prayertimes-remove-settings.flag'));
    end;
  end;
end;
