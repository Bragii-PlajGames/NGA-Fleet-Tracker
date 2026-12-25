#requires -Version 7.2
param([string]$SignedTracker, [switch]$Test)
$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
$stage="out/package"
New-Item -ItemType Directory -Force $stage | Out-Null
$archive="out/tools.zip"
if(!(Test-Path $archive)){
    Invoke-WebRequest 'https://github.com/landaire/wows-toolkit/releases/download/v1.1.5/wows_toolkit_tools_v1.1.5_win64.zip' -OutFile $archive
}
if((Get-FileHash $archive).Hash -ne '744ff029376c7f7304338e8b6d90676e4b7c3a2979dfee9ed403f1779ef59d1b'){throw 'Unexpected toolkit archive'}
$zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path $archive))
try {
    foreach($file in 'replayshark.exe','game_versions.toml','LICENSE','THIRD_PARTY_NOTICES.txt'){
        $dest=if($file -eq 'LICENSE'){'ReplayShark-LICENSE.txt'}else{$file}
        [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($file),(Join-Path $PSScriptRoot "$stage/$dest"),$true)
    }
} finally { $zip.Dispose() }
if((Get-FileHash "$stage/replayshark.exe").Hash -ne 'C5C0EBFBD99647CDF01B246A1ACEA23E4A14128915E7CF418858097C4249F292'){throw 'Unexpected reader'}
& ./src/MakeIcon.ps1

$framework="C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
$csc=Join-Path "C:\Program Files\dotnet\sdk" "$(dotnet --version)\Roslyn\bincore\csc.dll"
$refs="mscorlib","System","System.Core","System.Security","System.Web.Extensions","System.Windows.Forms","System.Drawing","System.Net.Http","System.IO.Compression","System.IO.Compression.FileSystem","System.Xml" | ForEach-Object {"/r:$framework\$_.dll"}
function Compile-Tracker {
 & dotnet $csc /nologo /nostdlib /optimize+ /platform:x64 /langversion:latest /utf8output /codepage:65001 @refs /resource:src/anchor.ico,anchor.ico /win32icon:src/anchor.ico /win32manifest:src/app.manifest src/Version.cs /deterministic+ @args
 if($LASTEXITCODE){throw 'Compilation failed'}
}

$app="$stage/NGA-Fleet-Tracker.exe"
if($SignedTracker){
    if((Get-AuthenticodeSignature $SignedTracker).Status -ne 'Valid'){throw 'Invalid signature'}
    $info=(Get-Item $SignedTracker).VersionInfo
    if($info.ProductName -ne 'NGA Fleet Tracker' -or $info.FileDescription -ne 'NGA Fleet Tracker' -or $info.ProductVersion -ne '2.2.0'){throw 'Unexpected signed app'}
    Copy-Item $SignedTracker $app -Force
}else{
    Compile-Tracker /target:winexe "/out:$app" src/Replay.cs src/RawReader.cs src/Tracker.cs
}
Copy-Item LICENSE,Readme.txt,PRIVACY.md,licenses/Lucide.txt $stage -Force
$files='NGA-Fleet-Tracker.exe','replayshark.exe','game_versions.toml','LICENSE','THIRD_PARTY_NOTICES.txt','Readme.txt','PRIVACY.md','Lucide.txt','ReplayShark-LICENSE.txt' | ForEach-Object {Join-Path $stage $_}
Compress-Archive -LiteralPath $files -DestinationPath out/tracker.zip -Force
Compile-Tracker /define:SETUP /target:winexe "/r:$framework\Microsoft.CSharp.dll" '/resource:PRIVACY.md,privacy' '/resource:out/tracker.zip,tracker.zip' /out:out/NGA-Fleet-Tracker-Setup.exe src/Setup.cs
if($Test){
    Compile-Tracker /target:exe /out:out/ReaderChecks.exe src/Replay.cs src/RawReader.cs src/ReaderChecks.cs
    & ./out/ReaderChecks.exe
    if($LASTEXITCODE){throw 'Reader tests failed'}
    Compile-Tracker /target:exe /define:OFFLINE_TEST /out:out/UiCheck.exe src/Replay.cs src/RawReader.cs src/Tracker.cs
    & ./out/UiCheck.exe dummy 123 offline
    if($LASTEXITCODE){throw 'Offline test failed'}
    $check=Start-Process ./out/NGA-Fleet-Tracker-Setup.exe -ArgumentList '--verify' -PassThru -WindowStyle Hidden -Wait
    if($check.ExitCode){throw 'Payload verification failed'}
    Write-Host 'Offline and installer checks passed.'
}
} finally { Pop-Location }
