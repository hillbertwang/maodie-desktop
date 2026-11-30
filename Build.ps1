param([switch]$Test)

$ErrorActionPreference = 'Stop'
$framework = if ([Environment]::Is64BitOperatingSystem) { 'Framework64' } else { 'Framework' }
$csc = Join-Path $env:WINDIR "Microsoft.NET/$framework/v4.0.30319/csc.exe"
if (-not (Test-Path -LiteralPath $csc)) {
    throw 'The Windows .NET Framework C# compiler was not found.'
}
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Path 'dist' -Force | Out-Null
    $common = @('/nologo', '/warn:4', '/warnaserror+', '/optimize+', '/reference:System.Drawing.dll',
        '/reference:System.Windows.Forms.dll')
    $sources = @('MaodieDesktop.cs', 'PetOptions.cs', 'AssemblyInfo.cs')
    & $csc @common /target:winexe '/out:dist\MaodieDesktop.exe' '/win32icon:assets\maodie.ico' '/resource:assets\maodie-atlas.png,Maodie.Atlas.png' '/resource:assets\hiss.wav,Maodie.Hiss.wav' @sources
    if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE." }
    if ($Test) {
        & $csc @common /target:exe /main:MaodieDesktop.BehaviorTests '/out:dist\BehaviorTests.exe' @sources 'tests\BehaviorTests.cs'
        if ($LASTEXITCODE -ne 0) { throw "Test build failed with exit code $LASTEXITCODE." }
        & '.\dist\BehaviorTests.exe'
        if ($LASTEXITCODE -ne 0) { throw "Tests failed with exit code $LASTEXITCODE." }
    }
} finally {
    Pop-Location
}
