; =============================================================================
; IBM System/370 Computer Room — Inno Setup 6 Windows Installer Script
; Produces a single self-contained ComputerRoom-Setup.exe including:
;   - ComputerRoom.exe + Unity 6 runtime
;   - Bundled MVS 3.8j TK5 Hercules distribution (mvs-tk5)
;   - USER_GUIDE.md
; =============================================================================

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#ifndef BuildDir
  #define BuildDir "..\Builds\Windows"
#endif

#ifndef OutputDir
  #define OutputDir "..\Releases"
#endif

[Setup]
AppId={{7F9D2C41-8E6A-4B53-9C1E-42A1B370C001}
AppName=IBM System/370 Computer Room
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
AppPublisher=Computer Room Project
AppSupportURL=https://github.com/
DefaultDirName={autopf}\ComputerRoom
DefaultGroupName=IBM System 370 Computer Room
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes
OutputDir={#OutputDir}
OutputBaseFilename=ComputerRoom-Setup-{#AppVersion}
Compression=lzma2/fast
SolidCompression=no
WizardStyle=modern
UninstallDisplayIcon={app}\ComputerRoom.exe

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Types]
Name: "full"; Description: "Complete Installation (Computer Room + Bundled MVS 3.8j TK5)"
Name: "compact"; Description: "Viewer Only (Connect to an Existing External Hercules Server)"
Name: "custom"; Description: "Custom Installation"; Flags: iscustom

[Components]
Name: "core"; Description: "IBM System/370 Computer Room (3D Mainframe Viewer)"; Types: full compact custom; Flags: fixed
Name: "tk5"; Description: "Bundled MVS 3.8j TK5 Mainframe Distribution (Hercules)"; Types: full

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Dirs]
; Ensure mvs-tk5 is user-writable for DASD, logs, printer/punch output even if installed system-wide
Name: "{app}\mvs-tk5"; Components: tk5; Permissions: users-modify
Name: "{app}\mvs-tk5\log"; Components: tk5; Permissions: users-modify
Name: "{app}\mvs-tk5\prt"; Components: tk5; Permissions: users-modify
Name: "{app}\mvs-tk5\pch"; Components: tk5; Permissions: users-modify
Name: "{app}\mvs-tk5\dasd"; Components: tk5; Permissions: users-modify
Name: "{app}\mvs-tk5\tape"; Components: tk5; Permissions: users-modify

[Files]
; Core Unity Windows x64 build (excluding mvs-tk5 so it can be an optional component, and Unity's DoNotShip debug folders)
Source: "{#BuildDir}\*"; DestDir: "{app}"; Components: core; Excludes: "mvs-tk5\*,mvs-tk5,*_BurstDebugInformation_DoNotShip\*,*_BackUpThisFolder_ButDontShipItWithYourGame\*"; Flags: ignoreversion recursesubdirs createallsubdirs

; Bundled MVS 3.8j TK5 distribution
Source: "{#BuildDir}\mvs-tk5\*"; DestDir: "{app}\mvs-tk5"; Components: tk5; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\IBM System 370 Computer Room"; Filename: "{app}\ComputerRoom.exe"; WorkingDir: "{app}"
Name: "{group}\Computer Room User Guide"; Filename: "{app}\USER_GUIDE.md"; WorkingDir: "{app}"
Name: "{group}\Uninstall IBM System 370 Computer Room"; Filename: "{uninstallexe}"
Name: "{autodesktop}\IBM System 370 Computer Room"; Filename: "{app}\ComputerRoom.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\ComputerRoom.exe"; Description: "{cm:LaunchProgram,IBM System/370 Computer Room}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent
