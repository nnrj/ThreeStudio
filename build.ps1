param([switch]$SkipNative, [switch]$NoInstaller, [switch]$Test, [string]$Inno)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$version = ([xml](Get-Content -LiteralPath "$root\Directory.Build.props" -Raw)).Project.PropertyGroup.Version
$dest = Join-Path $root 'dist'
$build = Join-Path $root 'build'
New-Item -ItemType Directory -Path $build,$dest,"$dest\sdk" -Force | Out-Null
$env:DOTNET_CLI_HOME = Join-Path $build 'dotnet-home'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = '0'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = '0'
$env:DOTNET_NOLOGO = '1'
if (!$SkipNative) { & "$root\Native\build.ps1" }
& "$root\Packaging\icon.ps1"
foreach ($project in 'Cli\three.csproj','Studio\ThreeStudio.csproj') {
    & dotnet publish "$root\$project" -c Release -o $dest --no-self-contained -p:DebugType=None -v minimal
    if ($LASTEXITCODE) { throw "Publish failed: $project" }
}
foreach ($file in 'ThreeUI.h','ThreeUI.lib','start.obj','ThreeUI.dll','PythonHost.exe','JavaHost.exe','PreviewHost.exe') {
    Copy-Item -LiteralPath "$build\sdk\$file" -Destination "$dest\sdk" -Force
}
Copy-Item -Path "$root\Sdk\*.in" -Destination "$dest\sdk" -Force
Copy-Item -LiteralPath "$root\Sdk\three_client.py" -Destination "$dest\sdk" -Force
$samples = foreach ($name in 'TextMeter','LineTidy','ListMaker','ShapeLab') {
    foreach ($file in 'project.three','main.rs','steps.json') { "Examples/$name/$file" }
}
$samples += 'Examples/LineTidy/Options.rs'
$samples += 'Examples/ShapeLab/crystal.obj'
$samples += 'Examples/CaseTools/project.three','Examples/CaseTools/main.bas','Examples/CaseTools/steps.json'
$documents = @('LICENSE','THIRD-PARTY-NOTICES.txt','README.md','README.zh.md')
$documents += Get-ChildItem -LiteralPath "$root\docs" -File -Filter '*.md' -Recurse | ForEach-Object {
    $_.FullName.Substring($root.Length + 1).Replace('\','/')
}
foreach ($relative in ($documents + $samples)) {
    $target = Join-Path $dest $relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $root $relative) -Destination $target -Force
}
if ($Test) {
    & dotnet build "$root\tests\WindowChecks\WindowChecks.csproj" -c Release -o "$build\checks" -m:1 -v minimal
    if ($LASTEXITCODE) { throw 'Studio test build failed.' }
    & "$build\checks\WindowChecks.exe" "$build\ui"
    if ($LASTEXITCODE) { throw 'Studio window tests failed.' }
    & python "$root\tests\verify.py"
    if ($LASTEXITCODE) { throw 'Integration tests failed.' }
    & python "$root\tests\verify_forms.py"
    if ($LASTEXITCODE) { throw 'Multi-form tests failed.' }
    & python "$root\tests\verify_modules.py"
    if ($LASTEXITCODE) { throw 'Source module tests failed.' }
    & python "$root\tests\verify_layout.py"
    if ($LASTEXITCODE) { throw 'Layout tests failed.' }
    & python "$root\tests\verify_containers.py"
    if ($LASTEXITCODE) { throw 'Container tests failed.' }
    & python "$root\tests\verify_graphics.py"
    if ($LASTEXITCODE) { throw 'Graphics tests failed.' }
    & python "$root\tests\verify_api.py"
    if ($LASTEXITCODE) { throw 'Automation API tests failed.' }
}
if (!$NoInstaller) {
    if (!$Inno) {
        $Inno = (& "$dest\three.exe" tools --json | ConvertFrom-Json).result.iscc
    }
    if (!$Inno) { throw 'Inno Setup 7 required. Set -Inno or use -NoInstaller.' }
    & $Inno /Q "/DStudioVersion=$version" "$root\Packaging\ThreeStudio.iss"
    if ($LASTEXITCODE) { throw 'Inno Setup failed.' }
    # Only package published application files. Keep local builds in Examples\*\out private.
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $files = @('ThreeStudio.exe','three.exe','ThreeStudio.dll','three.dll','ThreeCore.dll','ICSharpCode.AvalonEdit.dll',
               'ThreeStudio.runtimeconfig.json','ThreeStudio.deps.json','three.runtimeconfig.json','three.deps.json')
    $files += $samples
    $files += $documents
    $files += Get-ChildItem -LiteralPath "$dest\sdk" -File | ForEach-Object { 'sdk/' + $_.Name }
    $stream = [IO.File]::Create("$dest\ThreeStudio-$version-x64.zip")
    try {
        $zip = [IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($file in $files) {
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $dest $file),$file) | Out-Null
            }
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
    if ($Test) {
        & python "$root\tests\verify_release.py"
        if ($LASTEXITCODE) { throw 'Portable release verification failed.' }
    }
}
