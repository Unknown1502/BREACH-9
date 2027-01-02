$ErrorActionPreference = 'Stop'

$projectRoot = Resolve-Path (Join-Path $PSScriptRoot '..')
$playerPath = Join-Path $projectRoot 'Assets\Scripts\Player\PlayerController.cs'
$breachPath = Join-Path $projectRoot 'Assets\Scripts\Core\DualDoorBreach.cs'
$weaponPath = Join-Path $projectRoot 'Assets\Scripts\Player\PlayerWeapon.cs'

if (-not (Test-Path $playerPath)) {
    throw "R1 source contract failed: missing $playerPath"
}
if (-not (Test-Path $breachPath)) {
    throw "R2/R3 source contract failed: missing $breachPath"
}

$player = Get-Content -Raw $playerPath
$breach = Get-Content -Raw $breachPath
$weapon = Get-Content -Raw $weaponPath

function Assert-SourceContract {
    param(
        [string] $Source,
        [string] $Pattern,
        [string] $Contract
    )

    if ($Source -notmatch $Pattern) {
        throw "$Contract source contract failed: expected pattern $Pattern"
    }
}

Assert-SourceContract $player 'Cursor\.lockState\s*=\s*locked\s*\?\s*CursorLockMode\.Locked\s*:\s*CursorLockMode\.None' 'R1 cursor capture and release'
Assert-SourceContract $player 'Cursor\.visible\s*=\s*!locked' 'R1 cursor visibility'
Assert-SourceContract $player 'Input\.GetKeyDown\s*\(\s*KeyCode\.Escape' 'R1 Escape input'
Assert-SourceContract $player 'Input\.GetMouseButtonDown\s*\(\s*0\s*\)' 'R1 left click'
Assert-SourceContract $weapon 'ViewportPointToRay\s*\(\s*new\s+Vector3\s*\(\s*0\.5f\s*,\s*0\.5f' 'R1 center ray'
Assert-SourceContract $weapon 'Physics\.Raycast' 'R1 hitscan'
Assert-SourceContract $weapon 'Debug\.DrawLine' 'R1 tracer'

Assert-SourceContract $breach 'enum\s+EntryType' 'R2 entry enum'
Assert-SourceContract $breach 'event\s+Action\s*<\s*EntryType\s*>\s+OnBreachComplete' 'R2 completion event'
Assert-SourceContract $breach 'KeyCode\.Q' 'R2 fast input'
Assert-SourceContract $breach 'KeyCode\.E' 'R2 safe input'
Assert-SourceContract $breach 'KeyCode\.R' 'R3 reset input'
Assert-SourceContract $breach 'FastBreachDuration\s*=\s*0\.45f' 'R2 fast breach duration'
Assert-SourceContract $breach 'FastScoreMultiplier\s*=\s*2f' 'R2 fast multiplier'
Assert-SourceContract $breach 'FastSlowMotionDuration\s*=\s*1\.2f' 'R2 fast slow-motion duration'
Assert-SourceContract $breach 'FastSlowMotionScale\s*=\s*0\.35f' 'R2 fast slow-motion scale'
Assert-SourceContract $breach 'SafeBreachDuration\s*=\s*0\.7f' 'R2 safe breach duration'
Assert-SourceContract $breach 'SafeScoreMultiplier\s*=\s*1f' 'R2 safe multiplier'
Assert-SourceContract $breach 'SafeSlowMotionDuration\s*=\s*1\.8f' 'R2 safe slow-motion duration'
Assert-SourceContract $breach 'SafeSlowMotionScale\s*=\s*0\.45f' 'R2 safe slow-motion scale'
Assert-SourceContract $breach 'CurrentScoreMultiplier\s*=\s*FastScoreMultiplier' 'R2 fast multiplier availability'
Assert-SourceContract $breach 'CurrentScoreMultiplier\s*=\s*SafeScoreMultiplier' 'R2 safe multiplier availability'
Assert-SourceContract $breach 'OnBreachComplete\?\.Invoke\(_activeEntry\)' 'R2 completion emission'
Assert-SourceContract $breach 'Time\.unscaledDeltaTime' 'R2/R3 real-time transitions'
Assert-SourceContract $breach 'Time\.timeScale\s*=\s*1f' 'R3 time restoration'
Assert-SourceContract $breach 'ResetLook' 'R3 camera reset'
Assert-SourceContract $breach '_leftClosedPosition' 'R3 left door restoration'
Assert-SourceContract $breach '_rightClosedPosition' 'R3 right door restoration'

Write-Output 'Source contract checks passed (R1-R3).'