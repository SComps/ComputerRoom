; =============================================================================
; IBM Mainframe Computer Room — Inno Setup 6 Windows Installer Script
; Produces a single self-contained ComputerRoom-Setup.exe including:
;   - ComputerRoom.exe + Unity 6 runtime
;   - Bundled MVS 3.8j TK5 Hercules distribution (mvs-tk5)
;   - USER_GUIDE.md
; =============================================================================

#ifndef AppVersion
  #define AppVersion "1.2.0"
#endif

#ifndef BuildDir
  #define BuildDir "..\Builds\Windows"
#endif

#ifndef OutputDir
  #define OutputDir "..\Releases"
#endif

#ifndef IncludeTk5
  #define IncludeTk5 1
#endif

; BundleEdition: "MvsTk5" (default), "Vm370Ce", or "ViewerOnly"
#ifndef BundleEdition
  #if Str(IncludeTk5) == "0"
    #define BundleEdition "ViewerOnly"
  #else
    #define BundleEdition "MvsTk5"
  #endif
#endif

[Setup]
; Unified self-contained installation: TK5, VM/370-CE, and Viewer-Only all share one C:\ComputerRoom
; install root, one Unity runtime, and one Profiles\ folder, with per-profile Desktop shortcuts (-p).
AppId={{7F9D2C41-8E6A-4B53-9C1E-42A1B370C003}
AppName=IBM Mainframe Computer Room
DefaultDirName={sd}\ComputerRoom
DefaultGroupName=IBM Mainframe Computer Room
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
AppPublisher=Computer Room Project
AppSupportURL=https://github.com/
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableDirPage=no
DisableProgramGroupPage=yes
OutputDir={#OutputDir}
#if BundleEdition == "Vm370Ce"
OutputBaseFilename=ComputerRoom-Setup-VM370CE-{#AppVersion}
#elif Str(IncludeTk5) != "0"
OutputBaseFilename=ComputerRoom-Setup-{#AppVersion}
#else
OutputBaseFilename=ComputerRoom-Setup-ViewerOnly-{#AppVersion}
#endif
Compression=lzma2/fast
SolidCompression=no
WizardStyle=modern
SetupIconFile=ComputerRoom.ico
UninstallDisplayIcon={app}\ComputerRoom.exe

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Types]
#if BundleEdition == "Vm370Ce"
Name: "full"; Description: "Complete Installation (Computer Room + Bundled VM/370 Community Edition)"
Name: "compact"; Description: "Viewer Only (Connect to an Existing External Hercules Server)"
Name: "custom"; Description: "Custom Installation"; Flags: iscustom
#elif Str(IncludeTk5) != "0"
Name: "full"; Description: "Complete Installation (Computer Room + Bundled MVS 3.8j TK5)"
Name: "compact"; Description: "Viewer Only (Connect to an Existing External Hercules Server)"
Name: "custom"; Description: "Custom Installation"; Flags: iscustom
#else
Name: "compact"; Description: "Viewer Only (Connect to Your Existing MVS TK5 / VM/370 / Hercules Server)"
#endif

[Components]
#if BundleEdition == "Vm370Ce"
Name: "core"; Description: "IBM Mainframe Computer Room (3D Mainframe Viewer)"; Types: full compact custom; Flags: fixed
Name: "vm370"; Description: "Bundled VM/370 Community Edition (VM370CE.V1.R1.2 + Hercules HTTP Root)"; Types: full
#elif Str(IncludeTk5) != "0"
Name: "core"; Description: "IBM Mainframe Computer Room (3D Mainframe Viewer)"; Types: full compact custom; Flags: fixed
Name: "tk5"; Description: "Bundled MVS 3.8j TK5 Mainframe Distribution (Hercules)"; Types: full
#else
Name: "core"; Description: "IBM Mainframe Computer Room (3D Mainframe Viewer — No Mainframe OS Overwrite)"; Types: compact; Flags: fixed
#endif

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Dirs]
; Always create a user-writable Profiles folder right beside ComputerRoom.exe
Name: "{app}\Profiles"; Permissions: users-modify
#if BundleEdition == "Vm370Ce"
; Ensure VM370CE.V1.R1.2 is user-writable for shadow disks, logs, and unit-record I/O
Name: "{app}\VM370CE.V1.R1.2"; Components: vm370; Permissions: users-modify
Name: "{app}\VM370CE.V1.R1.2\io"; Components: vm370; Permissions: users-modify
Name: "{app}\VM370CE.V1.R1.2\disks"; Components: vm370; Permissions: users-modify
Name: "{app}\VM370CE.V1.R1.2\disks\shadows"; Components: vm370; Permissions: users-modify
#elif Str(IncludeTk5) != "0"
; Ensure mvs-tk5 is user-writable for DASD, logs, printer/punch output even if installed system-wide
Name: "{app}\mvs-tk5"; Components: tk5; Permissions: users-modify
Name: "{app}\mvs-tk5\log"; Components: tk5; Permissions: users-modify
Name: "{app}\mvs-tk5\prt"; Components: tk5; Permissions: users-modify
Name: "{app}\mvs-tk5\pch"; Components: tk5; Permissions: users-modify
Name: "{app}\mvs-tk5\dasd"; Components: tk5; Permissions: users-modify
Name: "{app}\mvs-tk5\tape"; Components: tk5; Permissions: users-modify
#endif

[Files]
; Core Unity Windows x64 build (strictly excludes mainframe bundles, test configs, logs, and Unity's DoNotShip debug folders)
Source: "{#BuildDir}\*"; DestDir: "{app}"; Components: core; Excludes: "mvs-tk5\*,mvs-tk5,VM370CE.V1.R1.2\*,VM370CE.V1.R1.2,herc-http-root\*,herc-http-root,computer_room_config.json,*.log,*_BurstDebugInformation_DoNotShip\*,*_BackUpThisFolder_ButDontShipItWithYourGame\*"; Flags: ignoreversion recursesubdirs createallsubdirs

#if BundleEdition == "Vm370Ce"
; Bundled VM/370 Community Edition + Hercules HTTP Root (VM370CE skipped if user chooses to keep existing installation)
Source: "{#BuildDir}\VM370CE.V1.R1.2\*"; DestDir: "{app}\VM370CE.V1.R1.2"; Components: vm370; Check: ShouldInstallVm370; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#BuildDir}\herc-http-root\*"; DestDir: "{app}\herc-http-root"; Components: vm370; Flags: ignoreversion recursesubdirs createallsubdirs
#elif Str(IncludeTk5) != "0"
; Bundled MVS 3.8j TK5 distribution (skipped if user chooses to keep an existing mvs-tk5 installation)
Source: "{#BuildDir}\mvs-tk5\*"; DestDir: "{app}\mvs-tk5"; Components: tk5; Check: ShouldInstallTk5; Flags: ignoreversion recursesubdirs createallsubdirs
#endif

[Icons]
; Create per-profile shortcuts for each bundled mainframe system present under {app},
; or a single general Computer Room shortcut for Viewer-Only installs.
Name: "{group}\TK5 Computer Room"; Filename: "{app}\ComputerRoom.exe"; Parameters: "-p ""MVS-TK5"""; WorkingDir: "{app}"; Check: HasTk5AfterInstall
Name: "{group}\VM-370CE Computer Room"; Filename: "{app}\ComputerRoom.exe"; Parameters: "-p ""VM370-CE"""; WorkingDir: "{app}"; Check: HasVm370AfterInstall
Name: "{group}\Computer Room"; Filename: "{app}\ComputerRoom.exe"; WorkingDir: "{app}"; Check: HasNoBundledSystemAfterInstall
Name: "{group}\Computer Room (First-Run Setup)"; Filename: "{app}\ComputerRoom.exe"; Parameters: "-FirstRun"; WorkingDir: "{app}"
Name: "{group}\Computer Room User Guide"; Filename: "{app}\USER_GUIDE.pdf"; WorkingDir: "{app}"
Name: "{group}\Uninstall IBM Mainframe Computer Room"; Filename: "{uninstallexe}"

Name: "{autodesktop}\TK5 Computer Room"; Filename: "{app}\ComputerRoom.exe"; Parameters: "-p ""MVS-TK5"""; WorkingDir: "{app}"; IconFilename: "{app}\ComputerRoom.exe"; Tasks: desktopicon; Check: HasTk5AfterInstall
Name: "{autodesktop}\VM-370CE Computer Room"; Filename: "{app}\ComputerRoom.exe"; Parameters: "-p ""VM370-CE"""; WorkingDir: "{app}"; IconFilename: "{app}\ComputerRoom.exe"; Tasks: desktopicon; Check: HasVm370AfterInstall
Name: "{autodesktop}\Computer Room"; Filename: "{app}\ComputerRoom.exe"; WorkingDir: "{app}"; IconFilename: "{app}\ComputerRoom.exe"; Tasks: desktopicon; Check: HasNoBundledSystemAfterInstall

[Run]
#if BundleEdition == "Vm370Ce"
Filename: "{app}\ComputerRoom.exe"; Parameters: "-p ""VM370-CE"""; Description: "{cm:LaunchProgram,VM-370CE Computer Room}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent; Check: HasVm370AfterInstall
Filename: "{app}\ComputerRoom.exe"; Description: "{cm:LaunchProgram,IBM Mainframe Computer Room}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent; Check: not HasVm370AfterInstall
#elif Str(IncludeTk5) != "0"
Filename: "{app}\ComputerRoom.exe"; Parameters: "-p ""MVS-TK5"""; Description: "{cm:LaunchProgram,TK5 Computer Room}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent; Check: HasTk5AfterInstall
Filename: "{app}\ComputerRoom.exe"; Description: "{cm:LaunchProgram,IBM Mainframe Computer Room}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent; Check: not HasTk5AfterInstall
#else
Filename: "{app}\ComputerRoom.exe"; Description: "{cm:LaunchProgram,IBM Mainframe Computer Room}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent
#endif

[UninstallDelete]
; Only remove Computer Room's own runtime folders/logs and remove {app} ONLY if empty,
; so any user-placed directories (custom Hercules installations, DASD, tapes, JCL, etc.) are preserved.
Type: filesandordirs; Name: "{app}\ComputerRoom_Data"
Type: filesandordirs; Name: "{app}\agent"
Type: files; Name: "{app}\computer_room_config.json"
Type: files; Name: "{app}\*.log"
Type: dirifempty; Name: "{app}"

[Code]
var
  ExistingInstallsPage: TInputOptionWizardPage;
  ExistingInstallDirs: array of String;
  ExistingInstallIsPerUser: array of Boolean;
  ExistingInstallRegKeys: array of String;
  ExistingInstallCount: Integer;
  ConvertPerUserRegKey: String;
  MigrateFromOldDir: String;
  DefaultNewInstallDir: String;
  KeepExistingTk5: Boolean;
  LastPromptedTk5Dir: String;
  KeepExistingVm370: Boolean;
  LastPromptedVm370Dir: String;

function HasExistingTk5(const AppDir: String): Boolean;
var
  Tk5Dir: String;
begin
  Tk5Dir := AddBackslash(AppDir) + 'mvs-tk5';
  Result := DirExists(Tk5Dir) and
            (FileExists(AddBackslash(Tk5Dir) + 'conf\tk5.cnf') or
             FileExists(AddBackslash(Tk5Dir) + 'mvs.bat'));
end;

function HasExistingVm370(const AppDir: String): Boolean;
var
  VmDir: String;
begin
  VmDir := AddBackslash(AppDir) + 'VM370CE.V1.R1.2';
  Result := DirExists(VmDir) and
            (FileExists(AddBackslash(VmDir) + 'vm370ce.conf') or
             DirExists(AddBackslash(VmDir) + 'disks'));
end;

function ShouldInstallTk5: Boolean;
begin
  Result := not KeepExistingTk5;
end;

function ShouldInstallVm370: Boolean;
begin
  Result := not KeepExistingVm370;
end;

function HasTk5AfterInstall: Boolean;
begin
  Result := HasExistingTk5(ExpandConstant('{app}'));
end;

function HasVm370AfterInstall: Boolean;
begin
  Result := HasExistingVm370(ExpandConstant('{app}'));
end;

function HasNoBundledSystemAfterInstall: Boolean;
begin
  Result := (not HasTk5AfterInstall) and (not HasVm370AfterInstall);
end;

procedure AddDetectedInstallIfValid(const RootKey: Integer; const AppGuid, FallbackLabel: String);
var
  SubKey, Loc, DispName, DispVer, NormLoc, LabelText, ScopeTag: String;
  I: Integer;
  IsPerUser: Boolean;
begin
  SubKey := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\' + AppGuid + '_is1';
  if not RegQueryStringValue(RootKey, SubKey, 'InstallLocation', Loc) then
    Exit;

  NormLoc := RemoveBackslashUnlessRoot(Trim(Loc));
  if (NormLoc = '') or (not DirExists(NormLoc)) then
    Exit;

  // Deduplicate if the same folder appears in both HKCU and HKLM
  for I := 0 to ExistingInstallCount - 1 do
  begin
    if CompareText(ExistingInstallDirs[I], NormLoc) = 0 then
      Exit;
  end;

  if not RegQueryStringValue(RootKey, SubKey, 'DisplayName', DispName) then
    DispName := FallbackLabel;
  if not RegQueryStringValue(RootKey, SubKey, 'DisplayVersion', DispVer) then
    DispVer := '';

  IsPerUser := (RootKey = HKEY_CURRENT_USER);
  if IsPerUser then
    ScopeTag := ' [Per-User -> Convert to All-Users]'
  else
    ScopeTag := '';

  if DispVer <> '' then
    LabelText := 'Upgrade ' + DispName + ' (v' + DispVer + ')' + ScopeTag + '  —  ' + NormLoc
  else
    LabelText := 'Upgrade ' + DispName + ScopeTag + '  —  ' + NormLoc;

  SetArrayLength(ExistingInstallDirs, ExistingInstallCount + 1);
  SetArrayLength(ExistingInstallIsPerUser, ExistingInstallCount + 1);
  SetArrayLength(ExistingInstallRegKeys, ExistingInstallCount + 1);
  ExistingInstallDirs[ExistingInstallCount] := NormLoc;
  ExistingInstallIsPerUser[ExistingInstallCount] := IsPerUser;
  ExistingInstallRegKeys[ExistingInstallCount] := SubKey;
  ExistingInstallCount := ExistingInstallCount + 1;
  ExistingInstallsPage.Add(LabelText);
end;

function InitializeSetup: Boolean;
begin
  ExistingInstallCount := 0;
  ConvertPerUserRegKey := '';
  MigrateFromOldDir := '';
  KeepExistingTk5 := False;
  LastPromptedTk5Dir := '';
  KeepExistingVm370 := False;
  LastPromptedVm370Dir := '';
  Result := True;
end;

function IsInsideProgramFiles(const DirPath: String): Boolean;
var
  LowPath: String;
begin
  LowPath := LowerCase(DirPath);
  Result := (Pos('\program files\', LowPath) > 0) or (Pos('\program files (x86)\', LowPath) > 0);
end;

function IsHerculesProcessRunning: Boolean;
var
  ResultCode: Integer;
begin
  Result := False;
  if Exec('powershell.exe',
    '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command "if (Get-Process -Name ''hercules'',''hercules64'' -ErrorAction SilentlyContinue) { exit 1 } else { exit 0 }"',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    Result := (ResultCode <> 0);
  end;
end;

function MigrateOldInstallData(const OldDir, NewDir: String; var ErrorMsg: String): Boolean;
var
  SafeOld, SafeNew, PsCmd: String;
  ResultCode: Integer;
begin
  Result := True;
  ErrorMsg := '';
  if (OldDir = '') or (NewDir = '') or (CompareText(RemoveBackslashUnlessRoot(OldDir), RemoveBackslashUnlessRoot(NewDir)) = 0) then
    Exit;

  if IsHerculesProcessRunning then
  begin
    ErrorMsg := 'Hercules is still running. Please shut down Hercules cleanly before migrating your mainframe installation, then run Setup again.';
    Result := False;
    Exit;
  end;

  SafeOld := RemoveBackslashUnlessRoot(OldDir);
  SafeNew := RemoveBackslashUnlessRoot(NewDir);
  StringChangeEx(SafeOld, '''', '''''', True);
  StringChangeEx(SafeNew, '''', '''''', True);

  // 1) Copy user/mainframe data (mvs-tk5, VM370CE.V1.R1.2, and any custom folders) from OldDir to NewDir
  //    using robocopy, skipping Computer Room's own binaries which Setup is about to install fresh.
  PsCmd :=
    '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command "' +
    '$old = ''' + SafeOld + '''; $new = ''' + SafeNew + '''; ' +
    'New-Item -ItemType Directory -Force -Path $new | Out-Null; ' +
    '& robocopy $old $new /E /R:2 /W:1 /XD ''ComputerRoom_Data'' ''agent'' /XF ''ComputerRoom.exe'' ''UnityPlayer.dll'' ''UnityCrashHandler64.exe'' ''dstorage.dll'' ''dstoragecore.dll'' ''USER_GUIDE.md'' ''USER_GUIDE.pdf'' ''unins*.*'' | Out-Null; ' +
    'if ($LASTEXITCODE -ge 8) { exit 10 }; ' +
    '$appData = Join-Path $env:USERPROFILE ''AppData\LocalLow\ComputerRoom\ComputerRoom''; ' +
    '$newProfiles = Join-Path $new ''Profiles''; ' +
    '$oldJson = $old.Replace(''\'', ''\\''); $newJson = $new.Replace(''\'', ''\\''); ' +
    'foreach ($scanRoot in @($appData, $newProfiles)) { ' +
      'if (Test-Path $scanRoot) { ' +
        'Get-ChildItem -Path $scanRoot -Recurse -Filter ''*.json'' -ErrorAction SilentlyContinue | ForEach-Object { ' +
          'try { ' +
            '$txt = [System.IO.File]::ReadAllText($_.FullName); ' +
            '$upd = $txt.Replace($oldJson, $newJson).Replace($old, $new); ' +
            'if ($upd -ne $txt) { [System.IO.File]::WriteAllText($_.FullName, $upd, [System.Text.UTF8Encoding]::new($false)); } ' +
          '} catch {} ' +
        '}; ' +
      '} ' +
    '}; ' +
    'Remove-Item -LiteralPath $old -Recurse -Force -ErrorAction SilentlyContinue; ' +
    'exit 0"';

  if (not Exec('powershell.exe', PsCmd, '', SW_HIDE, ewWaitUntilTerminated, ResultCode)) or (ResultCode <> 0) then
  begin
    ErrorMsg := 'Could not complete migration from ' + OldDir + ' to ' + NewDir + ' (code ' + IntToStr(ResultCode) + '). Your original files in ' + OldDir + ' were left untouched.';
    Result := False;
  end;
end;

procedure InitializeWizard;
var
  CurrentAppDir: String;
  I, DefaultIdx: Integer;
begin
  DefaultNewInstallDir := ExpandConstant('{sd}\ComputerRoom');

  ExistingInstallsPage := CreateInputOptionPage(
    wpWelcome,
    'Existing Computer Room Installations Detected',
    'Choose whether to upgrade an existing installation or install to a new folder.',
    'One or more existing Computer Room installations were found on this PC. ' +
    'Select an installation below to upgrade it in place (your existing MVS TK5 or VM/370-CE mainframe folders can be preserved untouched), ' +
    'or choose to install to a new folder on the next screen:',
    True,
    False
  );

  // Scan HKLM (All-Users) first, then HKCU (legacy Per-User) across all 3 editions
  AddDetectedInstallIfValid(HKEY_LOCAL_MACHINE, '{7F9D2C41-8E6A-4B53-9C1E-42A1B370C001}', 'TK5 Computer Room');
  AddDetectedInstallIfValid(HKEY_CURRENT_USER,  '{7F9D2C41-8E6A-4B53-9C1E-42A1B370C001}', 'TK5 Computer Room');
  AddDetectedInstallIfValid(HKEY_LOCAL_MACHINE, '{7F9D2C41-8E6A-4B53-9C1E-42A1B370C002}', 'VM-370CE Computer Room');
  AddDetectedInstallIfValid(HKEY_CURRENT_USER,  '{7F9D2C41-8E6A-4B53-9C1E-42A1B370C002}', 'VM-370CE Computer Room');
  AddDetectedInstallIfValid(HKEY_LOCAL_MACHINE, '{7F9D2C41-8E6A-4B53-9C1E-42A1B370C003}', 'Computer Room');
  AddDetectedInstallIfValid(HKEY_CURRENT_USER,  '{7F9D2C41-8E6A-4B53-9C1E-42A1B370C003}', 'Computer Room');

  if ExistingInstallCount > 0 then
  begin
    ExistingInstallsPage.Add('Install to a new / different folder (choose on next screen)');

    // Prefer pre-selecting this edition's own previous install dir if Inno Setup found it
    CurrentAppDir := RemoveBackslashUnlessRoot(Trim(WizardForm.DirEdit.Text));
    DefaultIdx := 0;
    for I := 0 to ExistingInstallCount - 1 do
    begin
      if CompareText(ExistingInstallDirs[I], CurrentAppDir) = 0 then
      begin
        DefaultIdx := I;
        Break;
      end;
    end;
    ExistingInstallsPage.SelectedValueIndex := DefaultIdx;
  end;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := False;
  if (ExistingInstallsPage <> nil) and (PageID = ExistingInstallsPage.ID) then
    Result := (ExistingInstallCount = 0);
end;

procedure TerminateRunningAppInDir(const AppDir: String);
var
  SafeDir, PsCmd: String;
  ResultCode: Integer;
begin
  if AppDir = '' then
    Exit;

  SafeDir := RemoveBackslashUnlessRoot(AppDir);
  StringChangeEx(SafeDir, '''', '''''', True);
  PsCmd :=
    '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command "' +
    '$d = ''' + SafeDir + '''; ' +
    'Get-Process -Name ''ComputerRoom'',''UnityCrashHandler64'',''UnityCrashHandler32'' -ErrorAction SilentlyContinue | ' +
    'Where-Object { $_.Path -and $_.Path.StartsWith($d, [System.StringComparison]::OrdinalIgnoreCase) } | ' +
    'Stop-Process -Force -ErrorAction SilentlyContinue"';

  if Exec('powershell.exe', PsCmd, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    Sleep(400);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  AppDir, MigErr: String;
begin
  Result := '';
  AppDir := ExpandConstant('{app}');

  // Force-close any hung ComputerRoom.exe or UnityCrashHandler64.exe running out of the target or old folder
  TerminateRunningAppInDir(AppDir);
  if MigrateFromOldDir <> '' then
    TerminateRunningAppInDir(MigrateFromOldDir);

  // If migrating out of Program Files, copy mvs-tk5 / VM370CE.V1.R1.2 / custom folders safely before installing
  if (MigrateFromOldDir <> '') and (CompareText(RemoveBackslashUnlessRoot(MigrateFromOldDir), RemoveBackslashUnlessRoot(AppDir)) <> 0) then
  begin
    if not MigrateOldInstallData(MigrateFromOldDir, AppDir, MigErr) then
    begin
      Result := MigErr;
      Exit;
    end;
    // Preserve the freshly migrated mainframe OS folders so Setup does not overwrite them with blank copies
    if HasExistingTk5(AppDir) then
      KeepExistingTk5 := True;
    if HasExistingVm370(AppDir) then
      KeepExistingVm370 := True;
  end;

#if BundleEdition == "Vm370Ce"
  if WizardSilent and WizardIsComponentSelected('vm370') and HasExistingVm370(AppDir) then
    KeepExistingVm370 := True;
#elif Str(IncludeTk5) != "0"
  if WizardSilent and WizardIsComponentSelected('tk5') and HasExistingTk5(AppDir) then
    KeepExistingTk5 := True;
#endif
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  SelIdx: Integer;
#if BundleEdition == "Vm370Ce"
  AppDir, VmDir: String;
#elif Str(IncludeTk5) != "0"
  AppDir, Tk5Dir: String;
#endif
begin
  Result := True;

  if (ExistingInstallsPage <> nil) and (CurPageID = ExistingInstallsPage.ID) then
  begin
    ConvertPerUserRegKey := '';
    MigrateFromOldDir := '';
    SelIdx := ExistingInstallsPage.SelectedValueIndex;
    if (SelIdx >= 0) and (SelIdx < ExistingInstallCount) then
    begin
      if ExistingInstallIsPerUser[SelIdx] and (not WizardSilent) then
      begin
        if MsgBox(
          'A previous Per-User installation was detected at:' + #13#10 +
          ExistingInstallDirs[SelIdx] + #13#10#13#10 +
          'Would you like to convert it to an All-Users installation?' + #13#10 +
          '• Your existing mainframe folders and custom files will be preserved untouched.' + #13#10 +
          '• The old per-user shortcut and uninstall entry will be replaced with a clean Public Desktop shortcut.' + #13#10#13#10 +
          'Click YES to convert and upgrade in place, or NO to choose a different option.',
          mbConfirmation, MB_YESNO or MB_DEFBUTTON1) <> IDYES then
        begin
          Result := False;
          Exit;
        end;
      end;
      if ExistingInstallIsPerUser[SelIdx] then
        ConvertPerUserRegKey := ExistingInstallRegKeys[SelIdx];

      // If the existing install is inside Program Files, offer to migrate it cleanly to C:\ComputerRoom*
      if IsInsideProgramFiles(ExistingInstallDirs[SelIdx]) and (not WizardSilent) then
      begin
        if MsgBox(
          'Your existing installation is inside Program Files:' + #13#10 +
          ExistingInstallDirs[SelIdx] + #13#10#13#10 +
          'Windows write-protects Program Files, which can cause issues with Hercules DASD, logs, and custom folders.' + #13#10#13#10 +
          'Would you like Setup to migrate your installation (including any mvs-tk5, VM370CE.V1.R1.2, and custom folders) to:' + #13#10 +
          DefaultNewInstallDir + ' ?' + #13#10#13#10 +
          'Click YES to migrate cleanly (Recommended). Click NO to keep it in Program Files.',
          mbConfirmation, MB_YESNO or MB_DEFBUTTON1) = IDYES then
        begin
          while IsHerculesProcessRunning do
          begin
            if MsgBox(
              'Hercules is currently running!' + #13#10#13#10 +
              'Please shut down Hercules cleanly before migrating your mainframe DASD and files, then click RETRY.' + #13#10 +
              '(Or click CANCEL to keep your installation in Program Files for now.)',
              mbError, MB_RETRYCANCEL) <> IDRETRY then
            begin
              MigrateFromOldDir := '';
              WizardForm.DirEdit.Text := ExistingInstallDirs[SelIdx];
              Exit;
            end;
          end;
          MigrateFromOldDir := ExistingInstallDirs[SelIdx];
          WizardForm.DirEdit.Text := DefaultNewInstallDir;
        end
        else
        begin
          WizardForm.DirEdit.Text := ExistingInstallDirs[SelIdx];
        end;
      end
      else
      begin
        WizardForm.DirEdit.Text := ExistingInstallDirs[SelIdx];
      end;
    end
    else
    begin
      WizardForm.DirEdit.Text := DefaultNewInstallDir;
    end;
  end;

#if BundleEdition == "Vm370Ce"
  if CurPageID = wpSelectComponents then
  begin
    AppDir := WizardDirValue;
    VmDir := AddBackslash(AppDir) + 'VM370CE.V1.R1.2';

    if WizardIsComponentSelected('vm370') and HasExistingVm370(AppDir) then
    begin
      if CompareText(LastPromptedVm370Dir, VmDir) <> 0 then
      begin
        LastPromptedVm370Dir := VmDir;
        if WizardSilent then
        begin
          KeepExistingVm370 := True;
        end
        else
        begin
          KeepExistingVm370 := (MsgBox(
            'An existing VM/370 Community Edition installation was detected at:' + #13#10 +
            VmDir + #13#10#13#10 +
            'Would you like to KEEP your existing VM370CE.V1.R1.2 folder (preserving your CMS minidisks, shadow disks, I/O files, and configuration)?' + #13#10#13#10 +
            'Click YES to keep your existing VM/370-CE untouched (Recommended).' + #13#10 +
            'Click NO to replace VM370CE.V1.R1.2 with a fresh copy.',
            mbConfirmation, MB_YESNO or MB_DEFBUTTON1) = IDYES);
        end;
      end;
    end
    else
    begin
      KeepExistingVm370 := False;
      LastPromptedVm370Dir := '';
    end;
  end;
#elif Str(IncludeTk5) != "0"
  if CurPageID = wpSelectComponents then
  begin
    AppDir := WizardDirValue;
    Tk5Dir := AddBackslash(AppDir) + 'mvs-tk5';

    if WizardIsComponentSelected('tk5') and HasExistingTk5(AppDir) then
    begin
      if CompareText(LastPromptedTk5Dir, Tk5Dir) <> 0 then
      begin
        LastPromptedTk5Dir := Tk5Dir;
        if WizardSilent then
        begin
          KeepExistingTk5 := True;
        end
        else
        begin
          KeepExistingTk5 := (MsgBox(
            'An existing MVS 3.8j TK5 installation was detected at:' + #13#10 +
            Tk5Dir + #13#10#13#10 +
            'Would you like to KEEP your existing mvs-tk5 folder (preserving your DASD volumes, JCL, tapes, and configuration)?' + #13#10#13#10 +
            'Click YES to keep your existing mvs-tk5 untouched (Recommended).' + #13#10 +
            'Click NO to replace mvs-tk5 with a fresh copy.',
            mbConfirmation, MB_YESNO or MB_DEFBUTTON1) = IDYES);
        end;
      end;
    end
    else
    begin
      KeepExistingTk5 := False;
      LastPromptedTk5Dir := '';
    end;
  end;
#endif
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo,
  MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
var
  S, AppDir: String;
begin
  S := '';
  AppDir := WizardDirValue;
  if MemoUserInfoInfo <> '' then S := S + MemoUserInfoInfo + NewLine + NewLine;
  if MemoDirInfo <> '' then
    S := S + MemoDirInfo + NewLine + NewLine
  else
    S := S + 'Destination location:' + NewLine + Space + AppDir + NewLine + NewLine;
  if MigrateFromOldDir <> '' then
    S := S + 'Migration:' + NewLine + Space + 'Migrating mainframe & custom data from ' + MigrateFromOldDir + ' to ' + AppDir + NewLine + NewLine;
  if MemoTypeInfo <> '' then S := S + MemoTypeInfo + NewLine + NewLine;
  if MemoComponentsInfo <> '' then S := S + MemoComponentsInfo + NewLine + NewLine;
#if BundleEdition == "Vm370Ce"
  if WizardIsComponentSelected('vm370') and HasExistingVm370(AppDir) then
  begin
    if KeepExistingVm370 then
      S := S + 'VM/370 Community Edition:' + NewLine + Space + 'Keeping existing installation (will not be overwritten)' + NewLine + NewLine
    else
      S := S + 'VM/370 Community Edition:' + NewLine + Space + 'Replacing existing installation with fresh bundled copy' + NewLine + NewLine;
  end;
  if HasExistingTk5(AppDir) then
    S := S + 'MVS 3.8j TK5:' + NewLine + Space + 'Existing mvs-tk5 folder detected (will be preserved untouched)' + NewLine + NewLine;
#elif Str(IncludeTk5) != "0"
  if WizardIsComponentSelected('tk5') and HasExistingTk5(AppDir) then
  begin
    if KeepExistingTk5 then
      S := S + 'MVS 3.8j TK5:' + NewLine + Space + 'Keeping existing installation (will not be overwritten)' + NewLine + NewLine
    else
      S := S + 'MVS 3.8j TK5:' + NewLine + Space + 'Replacing existing installation with fresh bundled copy' + NewLine + NewLine;
  end;
  if HasExistingVm370(AppDir) then
    S := S + 'VM/370 Community Edition:' + NewLine + Space + 'Existing VM370CE.V1.R1.2 folder detected (will be preserved untouched)' + NewLine + NewLine;
#else
  if HasExistingTk5(AppDir) then
    S := S + 'MVS 3.8j TK5:' + NewLine + Space + 'Existing mvs-tk5 folder detected (will be preserved untouched)' + NewLine + NewLine;
  if HasExistingVm370(AppDir) then
    S := S + 'VM/370 Community Edition:' + NewLine + Space + 'Existing VM370CE.V1.R1.2 folder detected (will be preserved untouched)' + NewLine + NewLine;
#endif
  if MemoGroupInfo <> '' then S := S + MemoGroupInfo + NewLine + NewLine;
  if MemoTasksInfo <> '' then S := S + MemoTasksInfo + NewLine + NewLine;
  Result := S;
end;

procedure UnblockFileAds(const FilePath: String);
begin
  if (FilePath <> '') and FileExists(FilePath) then
    DeleteFile(FilePath + ':Zone.Identifier');
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  UserDesktopDir, PublicDesktopDir, AppExe: String;
begin
  if CurStep = ssPostInstall then
  begin
    // If converting a legacy Per-User install to All-Users, clean up the old HKCU uninstall entry
    // and stale per-user Desktop shortcuts (often OneDrive-synced) so there are no duplicates.
    if ConvertPerUserRegKey <> '' then
    begin
      RegDeleteKeyIncludingSubkeys(HKEY_CURRENT_USER, ConvertPerUserRegKey);
      UserDesktopDir := ExpandConstant('{userdesktop}');
      if FileExists(AddBackslash(UserDesktopDir) + 'Computer Room.lnk') then
        DeleteFile(AddBackslash(UserDesktopDir) + 'Computer Room.lnk');
      if FileExists(AddBackslash(UserDesktopDir) + 'TK5 Computer Room.lnk') then
        DeleteFile(AddBackslash(UserDesktopDir) + 'TK5 Computer Room.lnk');
      if FileExists(AddBackslash(UserDesktopDir) + 'VM-370CE Computer Room.lnk') then
        DeleteFile(AddBackslash(UserDesktopDir) + 'VM-370CE Computer Room.lnk');
    end;

    // Strip any Mark-of-the-Web Zone.Identifier stream from ComputerRoom.exe and any created shortcuts
    AppExe := ExpandConstant('{app}\ComputerRoom.exe');
    UnblockFileAds(AppExe);
    PublicDesktopDir := ExpandConstant('{commondesktop}');
    UnblockFileAds(AddBackslash(PublicDesktopDir) + 'Computer Room.lnk');
    UnblockFileAds(AddBackslash(PublicDesktopDir) + 'TK5 Computer Room.lnk');
    UnblockFileAds(AddBackslash(PublicDesktopDir) + 'VM-370CE Computer Room.lnk');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  LocalLowRoot, CompanyDir, AppDataDir: String;
#if BundleEdition == "Vm370Ce" || Str(IncludeTk5) != "0"
  EditionDir: String;
#endif
  HasTk5Data, HasVm370Data, HasViewerData: Boolean;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    // Unity persistentDataPath on Windows: %USERPROFILE%\AppData\LocalLow\ComputerRoom\ComputerRoom
    LocalLowRoot := ExpandFileName(ExpandConstant('{localappdata}\..\LocalLow'));
    CompanyDir := LocalLowRoot + '\ComputerRoom';
    AppDataDir := CompanyDir + '\ComputerRoom';

#if BundleEdition == "Vm370Ce"
    EditionDir := AppDataDir + '\vm370';
    if DirExists(EditionDir) then
      DelTree(EditionDir, True, True, True);
#elif Str(IncludeTk5) != "0"
    EditionDir := AppDataDir + '\tk5';
    if DirExists(EditionDir) then
      DelTree(EditionDir, True, True, True);
#else
    // Viewer-Only stores its config/profiles/ExternalData directly in AppDataDir
    if FileExists(AppDataDir + '\computer_room_config.json') then
      DeleteFile(AppDataDir + '\computer_room_config.json');
    if DirExists(AppDataDir + '\profiles') then
      DelTree(AppDataDir + '\profiles', True, True, True);
    if DirExists(AppDataDir + '\ExternalData') then
      DelTree(AppDataDir + '\ExternalData', True, True, True);
#endif

    // If no other Computer Room edition has AppData remaining, remove the entire LocalLow\ComputerRoom tree and Unity PlayerPrefs
    HasTk5Data := DirExists(AppDataDir + '\tk5');
    HasVm370Data := DirExists(AppDataDir + '\vm370');
    HasViewerData := FileExists(AppDataDir + '\computer_room_config.json') or DirExists(AppDataDir + '\profiles');

    if (not HasTk5Data) and (not HasVm370Data) and (not HasViewerData) then
    begin
      if DirExists(CompanyDir) then
        DelTree(CompanyDir, True, True, True);
      RegDeleteKeyIncludingSubkeys(HKEY_CURRENT_USER, 'Software\ComputerRoom');
    end;

    // Only remove the install directory itself if it is completely empty,
    // preserving any user-placed subdirectories (custom Hercules installs, DASD, tapes, JCL, etc.)
    if DirExists(ExpandConstant('{app}')) then
      RemoveDir(ExpandConstant('{app}'));
  end;
end;
