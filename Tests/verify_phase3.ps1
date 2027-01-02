$ErrorActionPreference = 'Stop'

$projectRoot = Resolve-Path (Join-Path $PSScriptRoot '..')
$weaponPath = Join-Path $projectRoot 'Assets\Scripts\Player\PlayerWeapon.cs'
$breachPath = Join-Path $projectRoot 'Assets\Scripts\Core\DualDoorBreach.cs'
$actorPath = Join-Path $projectRoot 'Assets\Scripts\Enemies\Actor.cs'
$roomManagerPath = Join-Path $projectRoot 'Assets\Scripts\Gameplay\RoomManager.cs'
$roomStatePath = Join-Path $projectRoot 'Assets\Scripts\Gameplay\RoomState.cs'
$readmePath = Join-Path $projectRoot 'README.md'

foreach ($requiredPath in @($weaponPath, $breachPath, $actorPath, $roomManagerPath, $roomStatePath, $readmePath)) {
    if (-not (Test-Path $requiredPath)) {
        throw "Phase 3 source contract failed: missing $requiredPath"
    }
}

$weapon = [System.IO.File]::ReadAllText($weaponPath)
$breach = [System.IO.File]::ReadAllText($breachPath)
$actor = [System.IO.File]::ReadAllText($actorPath)
$roomManager = [System.IO.File]::ReadAllText($roomManagerPath)
$roomState = [System.IO.File]::ReadAllText($roomStatePath)
$readme = [System.IO.File]::ReadAllText($readmePath)

function Assert-SourceContract {
    param([string] $Source, [string] $Pattern, [string] $Contract)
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

Assert-SourceContract $weapon 'actor\.ApplyDamage\s*\(' 'R1 hitscan damage dispatch'
Assert-SourceContract $actor 'event\s+Action\s*<\s*Actor\s*,\s*DamageInfo\s*>\s+OnDied' 'R1 death event'
if ($actor -match '\bnew\s+Material\s*\(') {
    throw 'R1 visual contract failed: Actor must not allocate Materials.'
}

Assert-SourceContract $roomManager 'OnEnable\s*\(' 'R4 event subscription lifetime'
Assert-SourceContract $roomManager 'OnDisable\s*\(' 'R4 event unsubscription lifetime'
Assert-SourceContract $roomManager 'OnBreachStarted\s*\+=' 'R2 breach start subscription'
Assert-SourceContract $roomManager 'OnBreachStarted\s*-=' 'R4 breach start unsubscription'
Assert-SourceContract $roomManager 'OnBreachComplete\s*\+=' 'R2 breach completion subscription'
Assert-SourceContract $roomManager 'OnBreachComplete\s*-=' 'R4 breach completion unsubscription'
Assert-SourceContract $roomManager 'OnBreachReset\s*\+=' 'R4 coordinated reset subscription'
Assert-SourceContract $roomManager 'OnBreachReset\s*-=' 'R4 coordinated reset unsubscription'
Assert-SourceContract $roomManager 'OnRoomCleared' 'R3 room completion event'
Assert-SourceContract $roomManager 'TryRegisterKill' 'R3 once-only kill registration'
Assert-SourceContract $roomManager 'ResetRooms\s*\(' 'R4 room reset path'
if ($roomManager -match 'KeyCode\.R') {
    throw 'R4 reset ownership failed: RoomManager must not add another R-key handler.'
}
if ($roomManager -match '\b(Instantiate|Destroy)\s*\(') {
    throw 'R4 pooling contract failed: RoomManager must reuse pooled characters.'
}

Assert-SourceContract $breach 'event\s+Action\s+OnBreachReset' 'R4 Phase 2 reset notification'
Assert-SourceContract $breach '(?s)ResetBreach\s*\(\s*\).*?OnBreachReset\?\.Invoke\s*\(' 'R4 reset notification emission'
Assert-SourceContract $breach 'KeyCode\.Q' 'Q entry input retained'
Assert-SourceContract $breach 'KeyCode\.E' 'E entry input retained'
Assert-SourceContract $breach 'KeyCode\.R' 'R reset input remains owned by DualDoorBreach'
Assert-SourceContract $roomState 'enum\s+TargetType\s*\{[^}]*HostileDrone[^}]*FriendlyUnit[^}]*HoloDecoy[^}]*DataCore' 'R1 scored event coverage'
Assert-SourceContract $readme 'spawn point' 'R1-R4 pool and spawn-point documentation'

Add-Type -Path $roomStatePath

for ($cycle = 0; $cycle -lt 4; $cycle++) {
    $room = [Breach.Gameplay.RoomState]::new()
    $fast = [Breach.Gameplay.EncounterPlan]::Build($cycle, $true)
    $safe = [Breach.Gameplay.EncounterPlan]::Build($cycle, $false)
    Assert-True ($fast.Length -eq 5 -and $safe.Length -eq 3) "room $cycle FAST/SAFE hostile counts"
    $room.Activate($fast.Length)
    for ($slot = 0; $slot -lt $fast.Length; $slot++) {
        Assert-True (-not $room.IsRoomCleared) "room $cycle locked before kill $slot"
        Assert-True ($room.TryRegisterKill($slot)) "room $cycle kill $slot"
        Assert-True (-not $room.TryRegisterKill($slot)) "room $cycle kill $slot counted once"
    }
    Assert-True ($room.IsRoomCleared) "room $cycle clears"
    $room.Reset()
    Assert-True (-not $room.IsActive -and -not $room.TryRegisterKill(0)) "room $cycle reset"
}

Write-Output 'Phase 3 source contracts and RoomState behavior checks passed.'
