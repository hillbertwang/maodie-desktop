param([string]$Version = '1.0.0')

$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw 'Expected a numeric release version such as 1.0.0.'
}
$distribution = Join-Path $PSScriptRoot 'dist'
$executable = Join-Path $distribution 'MaodieDesktop.exe'
if (-not (Test-Path -LiteralPath $executable)) { throw 'Run Build.ps1 first.' }
$fileVersion = (Get-Item -LiteralPath $executable).VersionInfo.FileVersion
if ($fileVersion -ne "$Version.0") { throw "Executable version $fileVersion does not match $Version." }
$archive = Join-Path $distribution "MaodieDesktop-$Version-Windows.zip"
$checksums = Join-Path $distribution 'SHA256SUMS.txt'
Compress-Archive -LiteralPath $executable,(Join-Path $PSScriptRoot 'README.md') -DestinationPath $archive -Force
$lines = foreach ($file in $archive,$executable) {
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash.ToLowerInvariant()
    "$hash  $([IO.Path]::GetFileName($file))"
}
Set-Content -Encoding ascii -LiteralPath $checksums -Value $lines
Get-Item -LiteralPath $archive,$checksums | Select-Object Name,Length
