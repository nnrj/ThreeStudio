#ifndef StudioVersion
  #define StudioVersion "0.8.0"
#endif
[Setup]
AppId={{1EB5429A-B8A6-492D-A550-A754BD57ABEE}
AppName=ThreeStudio
AppVersion={#StudioVersion}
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
OutputBaseFilename=ThreeStudio-{#StudioVersion}-x64-Setup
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
Source: "..\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\docs\*.md"; DestDir: "{app}\docs"; Flags: ignoreversion recursesubdirs
Source: "..\Examples\TextMeter\project.three"; DestDir: "{app}\Examples\TextMeter"; Flags: onlyifdoesntexist
Source: "..\Examples\TextMeter\main.rs"; DestDir: "{app}\Examples\TextMeter"; Flags: onlyifdoesntexist
Source: "..\Examples\TextMeter\steps.json"; DestDir: "{app}\Examples\TextMeter"; Flags: onlyifdoesntexist
Source: "..\Examples\LineTidy\project.three"; DestDir: "{app}\Examples\LineTidy"; Flags: onlyifdoesntexist
Source: "..\Examples\LineTidy\main.rs"; DestDir: "{app}\Examples\LineTidy"; Flags: onlyifdoesntexist
Source: "..\Examples\LineTidy\Options.rs"; DestDir: "{app}\Examples\LineTidy"; Flags: onlyifdoesntexist
Source: "..\Examples\LineTidy\steps.json"; DestDir: "{app}\Examples\LineTidy"; Flags: onlyifdoesntexist
Source: "..\Examples\ListMaker\project.three"; DestDir: "{app}\Examples\ListMaker"; Flags: onlyifdoesntexist
Source: "..\Examples\ListMaker\main.rs"; DestDir: "{app}\Examples\ListMaker"; Flags: onlyifdoesntexist
Source: "..\Examples\ListMaker\steps.json"; DestDir: "{app}\Examples\ListMaker"; Flags: onlyifdoesntexist

Source: "..\Examples\CaseTools\project.three"; DestDir: "{app}\Examples\CaseTools"; Flags: onlyifdoesntexist
Source: "..\Examples\CaseTools\main.bas"; DestDir: "{app}\Examples\CaseTools"; Flags: onlyifdoesntexist
Source: "..\Examples\CaseTools\steps.json"; DestDir: "{app}\Examples\CaseTools"; Flags: onlyifdoesntexist

Source: "..\Examples\ShapeLab\project.three"; DestDir: "{app}\Examples\ShapeLab"; Flags: onlyifdoesntexist
Source: "..\Examples\ShapeLab\main.rs"; DestDir: "{app}\Examples\ShapeLab"; Flags: onlyifdoesntexist
Source: "..\Examples\ShapeLab\crystal.obj"; DestDir: "{app}\Examples\ShapeLab"; Flags: onlyifdoesntexist
Source: "..\Examples\ShapeLab\steps.json"; DestDir: "{app}\Examples\ShapeLab"; Flags: onlyifdoesntexist

[Icons]
Name: "{group}\ThreeStudio"; Filename: "{app}\ThreeStudio.exe"
