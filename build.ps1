param(
    [string]$DSPGameDir = $env:DSP_GAME_DIR,
    [string]$DSPProfileDir = $env:DSP_PROFILE_DIR
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($DSPGameDir)) {
    throw 'DSPGameDir is required. Pass -DSPGameDir or set DSP_GAME_DIR.'
}
if ([string]::IsNullOrWhiteSpace($DSPProfileDir)) {
    throw 'DSPProfileDir is required. Pass -DSPProfileDir or set DSP_PROFILE_DIR.'
}

$cscCandidates = @(
    'C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe',
    'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe',
    'C:\Program Files\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'
)
$csc = $cscCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $csc) {
    throw 'Roslyn csc.exe was not found. Install Visual Studio Build Tools with the C# compiler.'
}

$managed = Join-Path $DSPGameDir 'DSPGAME_Data\Managed'
$references = @(
    (Join-Path $DSPProfileDir 'BepInEx\core\0Harmony.dll'),
    (Join-Path $DSPProfileDir 'BepInEx\core\BepInEx.dll'),
    (Join-Path $DSPProfileDir 'BepInEx\plugins\CommonAPI-CommonAPI\CommonAPI.dll'),
    (Join-Path $DSPProfileDir 'BepInEx\plugins\CommonAPI-DSPModSave\DSPModSave.dll'),
    (Join-Path $DSPProfileDir 'BepInEx\plugins\xiaoye97-LDBTool\LDBTool.dll'),
    (Join-Path $managed 'Assembly-CSharp.dll'),
    (Join-Path $managed 'netstandard.dll'),
    (Join-Path $managed 'UnityEngine.dll'),
    (Join-Path $managed 'UnityEngine.CoreModule.dll'),
    (Join-Path $managed 'UnityEngine.InputLegacyModule.dll'),
    (Join-Path $managed 'UnityEngine.TextRenderingModule.dll'),
    (Join-Path $managed 'UnityEngine.UI.dll'),
    (Join-Path $managed 'UnityEngine.UIModule.dll')
)
foreach ($reference in $references) {
    if (-not (Test-Path -LiteralPath $reference)) {
        throw "Required assembly not found: $reference"
    }
}

$outputDirectory = Join-Path $PSScriptRoot 'bin\Release'
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$arguments = @(
    '/nologo',
    '/target:library',
    '/optimize+',
    '/debug:pdbonly',
    '/langversion:latest',
    "/out:$outputDirectory\MultipleDelivery-MOD.dll"
)
$arguments += $references | ForEach-Object { "/reference:$_" }
$arguments += @(
    (Join-Path $PSScriptRoot 'Properties\AssemblyInfo.cs'),
    (Join-Path $PSScriptRoot 'src\DispenserMutiFilterManager.cs'),
    (Join-Path $PSScriptRoot 'src\DispenserPatch.cs'),
    (Join-Path $PSScriptRoot 'src\CourierCapacityUIPatch.cs'),
    (Join-Path $PSScriptRoot 'src\MultipleDelivery.cs'),
    (Join-Path $PSScriptRoot 'src\UIControlPanelPatch.cs'),
    (Join-Path $PSScriptRoot 'src\UIPatch.cs')
)

& $csc $arguments
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE."
}

Get-Item -LiteralPath (Join-Path $outputDirectory 'MultipleDelivery-MOD.dll')
