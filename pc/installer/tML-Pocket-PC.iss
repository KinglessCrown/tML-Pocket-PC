#ifndef MyAppVersion
  #define MyAppVersion "0.6.0"
#endif

[Setup]
AppId={{8E74A8D2-4F5A-4B21-9A3E-7A45C9D0E12F}
AppName=tML-Pocket-PC
AppVersion={#MyAppVersion}
AppPublisher=KinglessCrown
AppPublisherURL=https://github.com/KinglessCrown/tML-Pocket-PC
DefaultDirName={localappdata}\Programs\tML-Pocket-PC
DefaultGroupName=tML-Pocket-PC
PrivilegesRequired=lowest
OutputDir=..\..\dist
OutputBaseFilename=tML-Pocket-PC-Setup-win-x64
SetupIconFile=..\TmlPocketPc.App\Assets\app.ico
UninstallDisplayIcon={app}\TmlPocketPc.App.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\..\dist\tML-Pocket-PC-win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\tML-Pocket-PC"; Filename: "{app}\TmlPocketPc.App.exe"
Name: "{group}\Uninstall tML-Pocket-PC"; Filename: "{uninstallexe}"
Name: "{autodesktop}\tML-Pocket-PC"; Filename: "{app}\TmlPocketPc.App.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\TmlPocketPc.App.exe"; Description: "{cm:LaunchProgram,tML-Pocket-PC}"; Flags: nowait postinstall skipifsilent
