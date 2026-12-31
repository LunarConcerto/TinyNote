# Run with PowerShell 7 from a Windows x64 machine.
param([Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location (Split-Path $PSScriptRoot)
if ($Version -notmatch '\A(0|[1-9][0-9]{0,2})\.(0|[1-9][0-9]{0,2})\.(0|[1-9][0-9]{0,4})\z' -or
    [version]$Version -gt [version]'255.255.65534' -or
    ([version]$Version).Minor -gt 255 -or ([version]$Version).Build -gt 65534) {
    throw 'Use MAJOR.MINOR.PATCH with ranges 0-255, 0-255 and 0-65534.'
}

$work = Join-Path $PWD "dist/build-$([guid]::NewGuid())"
$publish = Join-Path $work 'publish'
$out = Join-Path $PWD "dist/release/$Version"
$prefix = "TinyNote-v$Version-windows-amd64"
New-Item -ItemType Directory -Force $work,$out | Out-Null

dotnet build TinyNote.slnx -c Release
dotnet run --project TinyNote.Tests -c Release --no-build
dotnet publish TinyNote -c Release -r win-x64 --self-contained true -o $publish `
    "-p:Version=$Version" -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None
$exe = Join-Path $publish TinyNote.exe
if (!(Test-Path $exe) -or (Get-Item $exe).VersionInfo.FileVersion -ne "$Version.0") {
    throw 'Unexpected application version'
}

dotnet tool install wix --version 5.0.2 --tool-path "$work/tools"
$msi = Join-Path $out "$prefix-setup.msi"
& "$work/tools/wix.exe" build packaging/TinyNote.wxs -arch x64 -d "Version=$Version" `
    -d "PublishDir=$publish" -intermediateFolder "$work/obj" -pdbtype none -o $msi

$zip = Join-Path $out "$prefix-portable.zip"
Set-Content "$work/portable.flag" 'Keep this file beside TinyNote.exe to store notes in Data.'
Compress-Archive -LiteralPath $exe,"$work/portable.flag","$PWD/LICENSE" -DestinationPath $zip -Force -CompressionLevel NoCompression
Expand-Archive -LiteralPath $zip -DestinationPath "$work/check"
if (!(Test-Path "$work/check/portable.flag") -or
    (Get-FileHash "$work/check/TinyNote.exe").Hash -ne (Get-FileHash $exe).Hash) {
    throw 'Portable archive verification failed'
}
Get-FileHash $msi,$zip -Algorithm SHA256 | ForEach-Object {
    "$($_.Hash.ToLowerInvariant())  $(Split-Path $_.Path -Leaf)"
} | Set-Content "$out/SHA256SUMS.txt" -Encoding ascii
Get-ChildItem $out
