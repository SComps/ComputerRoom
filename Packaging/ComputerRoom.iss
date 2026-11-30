; =============================================================================
; IBM Mainframe Computer Room — Inno Setup 6 Windows Installer Script
; Produces a single self-contained ComputerRoom-Setup.exe including:
;   - ComputerRoom.exe + Unity 6 runtime
;   - Bundled MVS 3.8j TK5 Hercules distribution (mvs-tk5)
;   - USER_GUIDE.md
; =============================================================================

#ifndef AppVersion
  #define AppVersion "1.1.0"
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
#if BundleEdition == "Vm370Ce"
AppId={{7F9D2C41-8E6A-4B53-9C1E-42A1B370C002}
AppName=VM-370CE Computer Room
DefaultDirName={autopf}\ComputerRoom-VM370
DefaultGroupName=VM-370CE Computer Room
#elif Str(IncludeTk5) != "0"
AppId={{7F9D2C41-8E6A-4B53-9C1E-42A1B370C001}
AppName=TK5 Computer Room
DefaultDirName={autopf}\ComputerRoom-TK5
DefaultGroupName=TK5 Computer Room
#else
AppId={{7F9D2C41-8E6A-4B53-9C1E-42A1B370C003}
AppName=Computer Room
DefaultDirName={autopf}\ComputerRoom
DefaultGroupName=Computer Room
#endif
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
AppPublisher=Computer Room Project
AppSupportURL=https://github.com/
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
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

#if BundleEdition == "Vm370Ce"
[Dirs]
; Ensure VM370CE.V1.R1.2 is user-writable for shadow disks, logs, and unit-record I/O
Name: "{app}\VM370CE.V1.R1.2"; Components: vm370; Permissions: users-modify
Name: "{app}\VM370CE.V1.R1.2\io"; Components: vm370; Permissions: users-modify
Name: "{app}\VM370CE.V1.R1.2\disks"; Components: vm370; Permissions: users-modify
Name: "{app}\VM370CE.V1.R1.2\disks\shadows"; Components: vm370; Permissions: users-modify
#elif Str(IncludeTk5) != "0"
[Dirs]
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
#if BundleEdition == "Vm370Ce"
Name: "{group}\VM-370CE Computer Room"; Filename: "{app}\ComputerRoom.exe"; WorkingDir: "{app}"
Name: "{group}\VM-370CE Computer Room (First-Run Setup)"; Filename: "{app}\ComputerRoom.exe"; Parameters: "-FirstRun"; WorkingDir: "{app}"
Name: "{group}\Computer Room User Guide"; Filename: "{app}\USER_GUIDE.md"; WorkingDir: "{app}"
Name: "{group}\Uninstall VM-370CE Computer Room"; Filename: "{uninstallexe}"
Name: "{autodesktop}\VM-370CE Computer Room"; Filename: "{app}\ComputerRoom.exe"; WorkingDir: "{app}"; Tasks: desktopicon
#elif Str(IncludeTk5) != "0"
Name: "{group}\TK5 Computer Room"; Filename: "{app}\ComputerRoom.exe"; WorkingDir: "{app}"
Name: "{group}\TK5 Computer Room (First-Run Setup)"; Filename: "{app}\ComputerRoom.exe"; Parameters: "-FirstRun"; WorkingDir: "{app}"
Name: "{group}\Computer Room User Guide"; Filename: "{app}\USER_GUIDE.md"; WorkingDir: "{app}"
Name: "{group}\Uninstall TK5 Computer Room"; Filename: "{uninstallexe}"
Name: "{autodesktop}\TK5 Computer Room"; Filename: "{app}\ComputerRoom.exe"; WorkingDir: "{app}"; Tasks: desktopicon
#else
Name: "{group}\Computer Room"; Filename: "{app}\ComputerRoom.exe"; WorkingDir: "{app}"
Name: "{group}\Computer Room (First-Run Setup)"; Filename: "{app}\ComputerRoom.exe"; Parameters: "-FirstRun"; WorkingDir: "{app}"
Name: "{group}\Computer Room User Guide"; Filename: "{app}\USER_GUIDE.md"; WorkingDir: "{app}"
Name: "{group}\Uninstall Computer Room"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Computer Room"; Filename: "{app}\ComputerRoom.exe"; WorkingDir: "{app}"; Tasks: desktopicon
#endif

[Run]
Filename: "{app}\ComputerRoom.exe"; Description: "{cm:LaunchProgram,IBM Mainframe Computer Room}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Remove all runtime-created files (Hercules logs, printer/punch output, shadow disks, configs) and the install folder itself
Type: filesandordirs; Name: "{app}"

[Code]
#if Str(IncludeTk5) != "0"
var
  KeepExistingTk5: Boolean;
  LastPromptedTk5Dir: String;

function HasExistingTk5(const AppDir: String): Boolean;
var
  Tk5Dir: String;
begin
  Tk5Dir := AddBackslash(AppDir) + 'mvs-tk5';
  Result := DirExists(Tk5Dir) and
            (FileExists(AddBackslash(Tk5Dir) + 'conf\tk5.cnf') or
             FileExists(AddBackslash(Tk5Dir) + 'mvs.bat'));
end;

function ShouldInstallTk5: Boolean;
begin
  Result := not KeepExistingTk5;
end;

function InitializeSetup: Boolean;
begin
  KeepExistingTk5 := False;
  LastPromptedTk5Dir := '';
  Result := True;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if WizardSilent and WizardIsComponentSelected('tk5') and HasExistingTk5(ExpandConstant('{app}')) then
    KeepExistingTk5 := True;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  AppDir, Tk5Dir: String;
begin
  Result := True;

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
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo,
  MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
var
  S: String;
begin
  S := '';
  if MemoUserInfoInfo <> '' then S := S + MemoUserInfoInfo + NewLine + NewLine;
  if MemoDirInfo <> '' then S := S + MemoDirInfo + NewLine + NewLine;
  if MemoTypeInfo <> '' then S := S + MemoTypeInfo + NewLine + NewLine;
  if MemoComponentsInfo <> '' then S := S + MemoComponentsInfo + NewLine + NewLine;
  if WizardIsComponentSelected('tk5') and HasExistingTk5(WizardDirValue) then
  begin
    if KeepExistingTk5 then
      S := S + 'MVS 3.8j TK5:' + NewLine + Space + 'Keeping existing installation (will not be overwritten)' + NewLine + NewLine
    else
      S := S + 'MVS 3.8j TK5:' + NewLine + Space + 'Replacing existing installation with fresh bundled copy' + NewLine + NewLine;
  end;
  if MemoGroupInfo <> '' then S := S + MemoGroupInfo + NewLine + NewLine;
  if MemoTasksInfo <> '' then S := S + MemoTasksInfo + NewLine + NewLine;
  Result := S;
end;
#elif BundleEdition == "Vm370Ce"
var
  KeepExistingVm370: Boolean;
  LastPromptedVm370Dir: String;

function HasExistingVm370(const AppDir: String): Boolean;
var
  VmDir: String;
begin
  VmDir := AddBackslash(AppDir) + 'VM370CE.V1.R1.2';
  Result := DirExists(VmDir) and
            (FileExists(AddBackslash(VmDir) + 'vm370ce.conf') or
             DirExists(AddBackslash(VmDir) + 'disks'));
end;

function ShouldInstallVm370: Boolean;
begin
  Result := not KeepExistingVm370;
end;

function InitializeSetup: Boolean;
begin
  KeepExistingVm370 := False;
  LastPromptedVm370Dir := '';
  Result := True;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if WizardSilent and WizardIsComponentSelected('vm370') and HasExistingVm370(ExpandConstant('{app}')) then
    KeepExistingVm370 := True;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  AppDir, VmDir: String;
begin
  Result := True;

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
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo,
  MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
var
  S: String;
begin
  S := '';
  if MemoUserInfoInfo <> '' then S := S + MemoUserInfoInfo + NewLine + NewLine;
  if MemoDirInfo <> '' then S := S + MemoDirInfo + NewLine + NewLine;
  if MemoTypeInfo <> '' then S := S + MemoTypeInfo + NewLine + NewLine;
  if MemoComponentsInfo <> '' then S := S + MemoComponentsInfo + NewLine + NewLine;
  if WizardIsComponentSelected('vm370') and HasExistingVm370(WizardDirValue) then
  begin
    if KeepExistingVm370 then
      S := S + 'VM/370 Community Edition:' + NewLine + Space + 'Keeping existing installation (will not be overwritten)' + NewLine + NewLine
    else
      S := S + 'VM/370 Community Edition:' + NewLine + Space + 'Replacing existing installation with fresh bundled copy' + NewLine + NewLine;
  end;
  if MemoGroupInfo <> '' then S := S + MemoGroupInfo + NewLine + NewLine;
  if MemoTasksInfo <> '' then S := S + MemoTasksInfo + NewLine + NewLine;
  Result := S;
end;
#endif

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

    // Ensure the install directory itself is completely removed
    if DirExists(ExpandConstant('{app}')) then
      DelTree(ExpandConstant('{app}'), True, True, True);
  end;
end;
