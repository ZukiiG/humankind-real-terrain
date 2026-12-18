param(
    [Parameter(Mandatory = $true)]
    [string] $GamePath
)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GamePath 'Humankind_Data\Managed'
$core = Join-Path $GamePath 'BepInEx\core'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$references = @(
    (Join-Path $core 'BepInEx.dll'),
    (Join-Path $core '0Harmony.dll')
)
foreach ($name in @(
    'Amplitude.Framework.dll', 'Amplitude.dll', 'Amplitude.Core.dll',
    'Amplitude.Mercury.Firstpass.dll', 'Amplitude.Mercury.Data.dll',
    'UnityEngine.CoreModule.dll', 'UnityEngine.dll',
    'UnityEngine.IMGUIModule.dll', 'UnityEngine.InputLegacyModule.dll'
)) {
    $references += Join-Path $managed $name
}
foreach ($file in @($compiler) + $references) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing dependency: $file" }
}
$arguments = @('/nologo', '/target:library', '/optimize+',
    ('/out:' + (Join-Path $PSScriptRoot 'RealTerrain.dll')))
$arguments += $references | ForEach-Object { '/r:' + $_ }
$arguments += Join-Path $PSScriptRoot 'Source\RealTerrain.cs'
& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE" }
Write-Host 'Build complete.'
