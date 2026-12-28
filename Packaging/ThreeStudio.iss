#ifndef StudioVersion
  #define StudioVersion "1.0.0-beta.1"
#endif
[Setup]
AppId={{1EB5429A-B8A6-492D-A550-A754BD57ABEE}
AppName=ThreeStudio
AppVersion={#StudioVersion}
VersionInfoVersion=1.0.0.0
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
#include "..\build\ThreeStudio.files.iss"

[Icons]
Name: "{group}\ThreeStudio"; Filename: "{app}\ThreeStudio.exe"
