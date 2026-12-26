$ErrorActionPreference = 'Stop'

$projectRoot = Resolve-Path (Join-Path $PSScriptRoot '..')
$playerPath = Join-Path $projectRoot 'Assets\Scripts\Player\PlayerController.cs'
$breachPath = Join-Path $projectRoot 'Assets\Scripts\Core\DualDoorBreach.cs'
$targetPath = Join-Path $projectRoot 'Assets\Scripts\Gameplay\TargetEntity.cs'
$roomManagerPath = Join-Path $projectRoot 'Assets\Scripts\Gameplay\RoomManager.cs'
$roomStatePath = Join-Path $projectRoot 'Assets\Scripts\Gameplay\RoomState.cs'
$readmePath = Join-Path $projectRoot 'README.md'

foreach ($requiredPath in @($playerPath, $breachPath, $targetPath, $roomManagerPath, $roomStatePath, $readmePath)) {
    if (-not (Test-Path $requiredPath)) {
        throw "Phase 3 source contract failed: missing $requiredPath"
    }
}

$player = [System.IO.File]::ReadAllText($playerPath)
$breach = [System.IO.File]::ReadAllText($breachPath)
$target = [System.IO.File]::ReadAllText($targetPath)
$roomManager = [System.IO.File]::ReadAllText($roomManagerPath)
$roomState = [System.IO.File]::ReadAllText($roomStatePath)
$readme = [System.IO.File]::ReadAllText($readmePath)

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

function Assert-True {
    param([bool] $Condition, [string] $Contract)
    if (-not $Condition) {
        throw "$Contract behavior check failed."
    }
}

Assert-SourceContract $player 'hit\.collider\.GetComponent\s*<\s*TargetEntity\s*>\s*\(\s*\)\s*\?\.OnPulseHit\s*\(\s*(?:hit\.point)?\s*\)' 'R1 hitscan target dispatch'
Assert-SourceContract $target 'public\s+void\s+OnPulseHit\s*\(' 'R1 pulse entry point'
Assert-SourceContract $target 'event\s+Action\s*<\s*TargetType\s*,\s*bool\s*,\s*long\s*>\s+OnTargetResolved' 'R1 target resolution event'
Assert-SourceContract $target 'MaterialPropertyBlock' 'R1 property-block visuals'
Assert-SourceContract $target 'Time\.realtimeSinceStartupAsDouble' 'R2 unscaled reaction clock'
Assert-SourceContract $target 'OnTargetPenalty' 'R1 friendly and decoy penalty hook'
Assert-SourceContract $target 'decoyFlickerFrequency' 'R1 decoy shimmer'
Assert-SourceContract $target '(?s)DataCore.*?coreUnlocked|(?s)coreUnlocked.*?DataCore' 'R3 core lock gate'
if ($target -match '\bnew\s+Material\s*\(') {
    throw 'R1 visual contract failed: TargetEntity must not allocate Materials.'
}

Assert-SourceContract $roomManager 'OnEnable\s*\(' 'R4 event subscription lifetime'
Assert-SourceContract $roomManager 'OnDisable\s*\(' 'R4 event unsubscription lifetime'
Assert-SourceContract $roomManager 'OnBreachComplete\s*\+=' 'R2 breach completion subscription'
Assert-SourceContract $roomManager 'OnBreachComplete\s*-=' 'R4 breach completion unsubscription'
Assert-SourceContract $roomManager 'OnBreachReset\s*\+=' 'R4 coordinated reset subscription'
Assert-SourceContract $roomManager 'OnBreachReset\s*-=' 'R4 coordinated reset unsubscription'
Assert-SourceContract $roomManager 'CurrentScoreMultiplier' 'R2 entry multiplier propagation'
Assert-SourceContract $roomManager 'OnRoomCleared' 'R3 room completion event'
Assert-SourceContract $roomManager '_roomClearNotified' 'R3 once-only room completion guard'
Assert-SourceContract $roomManager '(?s)if\s*\(!_roomState\.IsRoomCleared\s*\|\|\s*_roomClearNotified\).*?_roomClearNotified\s*=\s*true.*?OnRoomCleared\?\.Invoke' 'R3 room completion emission guard'
Assert-SourceContract $roomManager 'ResetRoom\s*\(' 'R4 room reset path'
if ($roomManager -match 'KeyCode\.R') {
    throw 'R4 reset ownership failed: RoomManager must not add another R-key handler.'
}
if ($roomManager -match '\b(Instantiate|Destroy)\s*\(') {
    throw 'R4 pooling contract failed: RoomManager must reuse assigned targets.'
}

Assert-SourceContract $breach 'event\s+Action\s+OnBreachReset' 'R4 Phase 2 reset notification'
Assert-SourceContract $breach '(?s)ResetBreach\s*\(\s*\).*?OnBreachReset\?\.Invoke\s*\(' 'R4 reset notification emission'
Assert-SourceContract $roomState 'FastTargets' 'R2 FAST target preset'
Assert-SourceContract $roomState 'SafeTargets' 'R2 SAFE target preset'
Assert-SourceContract $roomState 'enum\s+TargetType\s*\{[^}]*HostileDrone[^}]*FriendlyUnit[^}]*HoloDecoy[^}]*DataCore' 'R1 target type coverage'
Assert-SourceContract $roomState 'TryResolve' 'R3 once-only room-slot resolution'
Assert-SourceContract $roomState 'requireClearBeforeCore' 'R3 configurable core gate'
Assert-SourceContract $roomState 'ReactionMilliseconds' 'R2 reaction-time conversion'
Assert-SourceContract $readme '# Phase 3' 'R1-R4 Phase 3 setup documentation'
Assert-SourceContract $readme 'spawn point' 'R1-R4 pool and spawn-point setup'

Add-Type -Path $roomStatePath

$fast = [Breach.Gameplay.RoomState]::new()
$fast.Activate($true, $true, 2.0, 100.0)
Assert-True ($fast.TargetCount -eq 7) 'FAST preset target count'
Assert-True ($fast.RemainingHostiles -eq 3) 'FAST preset hostile count'
Assert-True ($fast.ScoreMultiplier -eq 2.0) 'FAST multiplier tag'
Assert-True ($fast.GetTargetType(0) -eq [Breach.Gameplay.TargetType]::HostileDrone) 'HostileDrone type'
Assert-True ($fast.GetTargetType(3) -eq [Breach.Gameplay.TargetType]::FriendlyUnit) 'FriendlyUnit type'
Assert-True ($fast.GetTargetType(4) -eq [Breach.Gameplay.TargetType]::HoloDecoy) 'HoloDecoy type'
Assert-True ($fast.GetTargetType(6) -eq [Breach.Gameplay.TargetType]::DataCore) 'DataCore type'
Assert-True ([Breach.Gameplay.RoomState]::ReactionMilliseconds(100.0, 100.125) -eq 125) 'unscaled reaction milliseconds'

Assert-True (-not $fast.IsCoreUnlocked) 'locked core before hostile clearance'
Assert-True (-not $fast.TryResolve(6, [Breach.Gameplay.TargetType]::DataCore, $true)) 'locked core does not resolve'
Assert-True (-not $fast.TryResolve(0, [Breach.Gameplay.TargetType]::FriendlyUnit, $false)) 'slot rejects a mismatched target type'
Assert-True (-not $fast.TryResolve(0, [Breach.Gameplay.TargetType]::HostileDrone, $false)) 'hostile slot rejects invalid credit'
Assert-True ($fast.TryResolve(0, [Breach.Gameplay.TargetType]::HostileDrone, $true)) 'first hostile resolves'
Assert-True (-not $fast.TryResolve(0, [Breach.Gameplay.TargetType]::HostileDrone, $true)) 'hostile cannot resolve twice'
Assert-True ($fast.TryResolve(3, [Breach.Gameplay.TargetType]::FriendlyUnit, $false)) 'friendly penalty hit consumes its slot'
Assert-True ($fast.TryResolve(4, [Breach.Gameplay.TargetType]::HoloDecoy, $false)) 'decoy hit consumes its slot'
Assert-True ($fast.TryResolve(5, [Breach.Gameplay.TargetType]::HoloDecoy, $false)) 'second decoy hit consumes its slot'
Assert-True ($fast.TryResolve(1, [Breach.Gameplay.TargetType]::HostileDrone, $true)) 'second hostile resolves'
Assert-True ($fast.TryResolve(2, [Breach.Gameplay.TargetType]::HostileDrone, $true)) 'third hostile resolves'
Assert-True ($fast.IsCoreUnlocked) 'core unlocks after all hostiles'
Assert-True ($fast.TryResolve(6, [Breach.Gameplay.TargetType]::DataCore, $true)) 'unlocked core resolves'
Assert-True ($fast.IsRoomCleared) 'FAST objective clears'
Assert-True (-not $fast.TryResolve(6, [Breach.Gameplay.TargetType]::DataCore, $true)) 'core cannot resolve twice'

$safe = [Breach.Gameplay.RoomState]::new()
$safe.Activate($false, $false, 1.0, 200.0)
Assert-True ($safe.TargetCount -eq 5) 'SAFE preset target count'
Assert-True ($safe.RemainingHostiles -eq 2) 'SAFE preset hostile count'
Assert-True ($safe.ScoreMultiplier -eq 1.0) 'SAFE multiplier tag'
Assert-True ($safe.IsCoreUnlocked) 'immediate-capture core unlock'
Assert-True ($safe.TryResolve(4, [Breach.Gameplay.TargetType]::DataCore, $true)) 'immediate DataCore capture'
Assert-True ($safe.IsRoomCleared) 'immediate DataCore capture completes objective'
Assert-True ($safe.RemainingHostiles -eq 2) 'early capture preserves unneutralized hostiles'

for ($cycle = 0; $cycle -lt 3; $cycle++) {
    $safe.Reset()
    Assert-True (-not $safe.IsActive) "cycle $cycle room reset deactivates state"
    $safe.Activate(($cycle % 2) -eq 0, $true, 2.0, 300.0 + $cycle)
    $expectedHostiles = if (($cycle % 2) -eq 0) { 3 } else { 2 }
    Assert-True ($safe.RemainingHostiles -eq $expectedHostiles) "cycle $cycle alternating entry activation"
    $safe.Reset()
    Assert-True ($safe.TargetCount -eq 0 -and $safe.ScoreMultiplier -eq 1.0) "cycle $cycle reset clears pool state and multiplier"
}

Assert-SourceContract $breach 'KeyCode\.Q' 'Q entry input retained'
Assert-SourceContract $breach 'KeyCode\.E' 'E entry input retained'
Assert-SourceContract $breach 'KeyCode\.R' 'R reset input remains owned by DualDoorBreach'

Write-Output 'Phase 3 source contracts and RoomState behavior checks passed.'