; Akamsi: Windows installer (Inno Setup 6/7)
; Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios · Game Designer: Raihanna Feyza Jasmine
; Built by deployment/build-installers.sh, which passes AppVersion, SourceDir, OutputDir and RepoRoot.

#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\..\artifacts\publish\win-x64\Akamsi"
#endif
#ifndef OutputDir
  #define OutputDir "..\..\artifacts\installers"
#endif
#ifndef RepoRoot
  #define RepoRoot "..\.."
#endif

[Setup]
AppId={{7B0E4C1A-8D3F-4E5B-9A61-A4A3510000C1}
AppName=Akamsi
AppVersion={#AppVersion}
AppVerName=Akamsi {#AppVersion}
AppPublisher=Syubadubin Studios
AppCopyright=Copyright (C) 2026 Ariana Mischa Fadhila, Syubadubin Studios
AppComments=Anak Kampung Sini. Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios. Game Designer: Raihanna Feyza Jasmine.
DefaultDirName={autopf}\Akamsi
DefaultGroupName=Akamsi
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename=Akamsi-{#AppVersion}-win-x64-setup
SetupIconFile={#RepoRoot}\assets\branding\akamsi.ico
UninstallDisplayIcon={app}\Akamsi.exe
LicenseFile={#RepoRoot}\LICENSE
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
VersionInfoVersion={#AppVersion}
VersionInfoCompany=Syubadubin Studios
VersionInfoDescription=Akamsi Setup

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
WelcomeLabel2=This will install [name/ver] on your computer: the Akamsi Player with 9 built-in games, Akamsi Studio and the dedicated server.%n%nIni akan memasang [name/ver]: Akamsi Player dengan 9 game bawaan, Akamsi Studio, dan server khusus.%n%nDibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios.%nGame Designer: Raihanna Feyza Jasmine.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "install.ps1,uninstall.ps1"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Akamsi"; Filename: "{app}\Akamsi.exe"; WorkingDir: "{app}"
Name: "{group}\Akamsi Studio"; Filename: "{app}\AkamsiStudio.exe"; WorkingDir: "{app}"
Name: "{group}\{cm:UninstallProgram,Akamsi}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Akamsi"; Filename: "{app}\Akamsi.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\Akamsi.exe"; Description: "{cm:LaunchProgram,Akamsi}"; Flags: nowait postinstall skipifsilent
