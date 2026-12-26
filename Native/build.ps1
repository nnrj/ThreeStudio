$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dest = Join-Path $root 'build\sdk'
New-Item -Path $dest -ItemType Directory -Force | Out-Null
$locator = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $locator -latest -prerelease -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'MSVC x64 Build Tools and Windows SDK are required.' }
$env:STUDIO_VCVARS = Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$vars = & $env:ComSpec /d /c 'call "%STUDIO_VCVARS%" >nul && set'
if ($LASTEXITCODE) { throw 'MSVC environment failed.' }
foreach ($line in $vars) {
    if ($line -match '^([^=]+)=(.*)$') { [Environment]::SetEnvironmentVariable($Matches[1], $Matches[2], 'Process') }
}
function Invoke-Compiler([string[]]$Parameters) {
    & cl.exe /nologo /MT /std:c++20 /O1 /W4 /utf-8 /EHsc /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00 @Parameters
    if ($LASTEXITCODE) { throw 'C++ compiler failed.' }
}
Push-Location $dest
try {
    Invoke-Compiler @('/c', "$PSScriptRoot\ThreeUI.cpp", "$PSScriptRoot\start.cpp")
    & lib.exe /nologo /OUT:ThreeUI.lib ThreeUI.obj
    if ($LASTEXITCODE) { throw 'Native library build failed.' }
    & link.exe /nologo /DLL /OUT:ThreeUI.dll /IMPLIB:Import.lib "/DEF:$PSScriptRoot\exports.def" ThreeUI.obj /MANIFEST:EMBED
    if ($LASTEXITCODE) { throw 'Native DLL build failed.' }
    Invoke-Compiler @("$PSScriptRoot\preview.cpp", 'ThreeUI.lib', '/Fe:PreviewHost.exe', '/link', '/SUBSYSTEM:WINDOWS')
    Invoke-Compiler @('/DPYTHON', "$PSScriptRoot\launcher.cpp", '/Fe:PythonHost.exe', '/link', '/SUBSYSTEM:WINDOWS','user32.lib')
    Invoke-Compiler @("$PSScriptRoot\launcher.cpp", '/Fe:JavaHost.exe', '/link', '/SUBSYSTEM:WINDOWS','user32.lib')
    Copy-Item -LiteralPath "$PSScriptRoot\ThreeUI.h" -Destination $dest
    Copy-Item -Path "$root\Sdk\*.in" -Destination $dest
} finally { Pop-Location }
