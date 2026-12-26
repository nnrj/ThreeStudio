[Setup]
AppId={{1EB5429A-B8A6-492D-A550-A754BD57ABEE}
AppName=ThreeStudio
AppVersion=0.1.0
DefaultDirName={userpf}\ThreeStudio
DefaultGroupName=ThreeStudio
DisableDirPage=no
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile=..\build\studio.ico
UninstallDisplayIcon={app}\ThreeStudio.exe
WizardStyle=modern
OutputDir=..\dist
OutputBaseFilename=ThreeStudio-0.1.0-x64-Setup
Compression=lzma2
SolidCompression=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "zhcn"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
Name: "zhtw"; MessagesFile: "compiler:Languages\ChineseTraditional.isl"
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[Files]
Source: "..\dist\ThreeStudio.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\three.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\*.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\*.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\sdk\*"; DestDir: "{app}\sdk"; Flags: ignoreversion recursesubdirs
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.zh.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\docs\*.md"; DestDir: "{app}\docs"; Flags: ignoreversion recursesubdirs
Source: "..\Examples\TextMeter\project.three"; DestDir: "{app}\Examples\TextMeter"; Flags: onlyifdoesntexist
Source: "..\Examples\TextMeter\main.rs"; DestDir: "{app}\Examples\TextMeter"; Flags: onlyifdoesntexist
Source: "..\Examples\TextMeter\steps.json"; DestDir: "{app}\Examples\TextMeter"; Flags: onlyifdoesntexist

[Icons]
Name: "{group}\ThreeStudio"; Filename: "{app}\ThreeStudio.exe"
