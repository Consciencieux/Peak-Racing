[Setup]
AppId={{6E6F5B44-BC97-4F5C-9683-98DAA2347620}
AppName=Peak Racing
AppVersion={#Version}
DefaultDirName={localappdata}\Programs\Peak Racing
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
UninstallDisplayIcon={app}\Peak Racing.exe
WizardStyle=modern

[Files]
Source: "{#GameDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Peak Racing"; Filename: "{app}\Peak Racing.exe"
