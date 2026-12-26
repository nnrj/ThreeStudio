param([switch]$SkipNative, [switch]$NoInstaller, [switch]$Test, [string]$Inno)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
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
$example = Join-Path $dest 'Examples\TextMeter'
New-Item -ItemType Directory -Path $example -Force | Out-Null
foreach ($file in 'project.three','main.rs','steps.json') {
    Copy-Item -LiteralPath "$root\Examples\TextMeter\$file" -Destination $example -Force
}
$documents = @('LICENSE','README.md','README.zh.md')
$documents += Get-ChildItem -LiteralPath "$root\docs" -File -Filter '*.md' -Recurse | ForEach-Object {
    $_.FullName.Substring($root.Length + 1).Replace('\','/')
}
foreach ($relative in $documents) {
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
}
if (!$NoInstaller) {
    if (!$Inno) {
        $Inno = (& "$dest\three.exe" tools --json | ConvertFrom-Json).result.iscc
    }
    if (!$Inno) { throw 'Inno Setup 7 required. Set -Inno or use -NoInstaller.' }
    & $Inno /Q "$root\Packaging\ThreeStudio.iss"
    if ($LASTEXITCODE) { throw 'Inno Setup failed.' }
    # Only package published application files. Keep local builds in Examples\*\out private.
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $files = @('ThreeStudio.exe','three.exe','ThreeStudio.dll','three.dll','ThreeCore.dll',
               'ThreeStudio.runtimeconfig.json','ThreeStudio.deps.json','three.runtimeconfig.json','three.deps.json',
               'Examples/TextMeter/project.three','Examples/TextMeter/main.rs','Examples/TextMeter/steps.json')
    $files += $documents
    $files += Get-ChildItem -LiteralPath "$dest\sdk" -File | ForEach-Object { 'sdk/' + $_.Name }
    $stream = [IO.File]::Create("$dest\ThreeStudio-0.1.0-x64.zip")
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
