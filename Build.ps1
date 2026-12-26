param(
    [Parameter(Mandatory = $true)]
    [string] $GamePath
)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GamePath 'Humankind_Data\Managed'
$core = Join-Path $GamePath 'BepInEx\core'
$windowsBuild = $env:OS -eq 'Windows_NT'
$flags = @('-nologo', '-optimize+')
if ($windowsBuild) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
} else {
    $compiler = (Get-Command mcs -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
    $flags += @('-sdk:4', '-langversion:5')
}
$references = @(
    (Join-Path $core 'BepInEx.dll'),
    (Join-Path $core '0Harmony.dll'),
    (Join-Path $managed 'UnityEngine.CoreModule.dll'),
    (Join-Path $managed 'UnityEngine.dll'),
    (Join-Path $managed 'UnityEngine.IMGUIModule.dll'),
    (Join-Path $managed 'UnityEngine.InputLegacyModule.dll')
)
foreach ($file in @($compiler) + $references) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing dependency: $file" }
}
$arguments = $flags + @('-target:library', ('-out:' + (Join-Path $PSScriptRoot 'RealTerrain.dll')))
$arguments += $references | ForEach-Object { '-r:' + $_ }
$arguments += Join-Path $PSScriptRoot 'Source/RealTerrain.cs'
& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE" }
Write-Host 'Build complete.'
