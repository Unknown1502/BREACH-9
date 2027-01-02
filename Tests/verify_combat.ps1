# Behaviour checks for kill scoring, combo window, timer hold and encounter plans (pure C#).
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
Add-Type -Path @((Join-Path $root 'Assets\Scripts\Gameplay\RoomState.cs'), (Join-Path $root 'Assets\Scripts\Core\RunState.cs'))

function Assert-True { param([bool] $Condition, [string] $Contract) if (-not $Condition) { throw "$Contract behavior check failed." } }

$run = [Breach.Core.RunState]::new()
Assert-True (-not $run.RegisterKill($false, 10)) 'kill is rejected while idle'
$run.StartRun() | Out-Null
$run.SetEntryMultiplier(2.0) | Out-Null

$run.HoldTimer()
$run.Tick(5.0, $false)
Assert-True ($run.TimeRemaining -eq 60.0) 'R3 initial door does not consume time'
$run.ReleaseTimer()

Assert-True ($run.RegisterKill($false, 100) -and $run.TotalScore -eq 500 -and $run.LastAward -eq 500) 'R1 first FAST kill 500'
Assert-True ($run.RegisterKill($false, 100) -and $run.TotalScore -eq 1500) 'R1 second FAST kill 1000'
Assert-True ($run.RegisterKill($false, 100) -and $run.TotalScore -eq 3000) 'R1 third FAST kill 1500'
Assert-True ($run.Kills -eq 3 -and $run.BestChain -eq 3) 'kill count and best chain'

$run.Tick($run.ComboWindowSeconds + 0.1, $false)
Assert-True ($run.Combo -eq 1) 'R2 combo window expiry resets combo'
Assert-True ($run.RegisterKill($false, 100) -and $run.LastAward -eq 500) 'R2 kill after expiry scores x1'

$before = $run.TotalScore
Assert-True ($run.RegisterKill($true, 100) -and ($run.TotalScore - $before) -eq (1000 + $run.HeadshotBonus * 2)) 'headshot bonus applied with multiplier'

$run.RecordTargetResolved([Breach.Gameplay.TargetType]::FriendlyUnit, $false, 0) | Out-Null
Assert-True ($run.Combo -eq 1) 'R2 civilian hit breaks combo'

$run.RegisterShot(); $run.RegisterHit(); $run.RegisterHit()
Assert-True ($run.AccuracyPercent -le 100.0) 'accuracy never exceeds 100'

for ($i = 0; $i -lt 40; $i++) { $run.RegisterKill($false, 1) | Out-Null }
Assert-True ($run.TimeRemaining -le $run.MaximumTimeSeconds) 'timer is capped'

$before = $run.TotalScore
Assert-True ($run.RegisterLoot() -and ($run.TotalScore - $before) -eq 600) 'loot is a small optional bonus'

$run.EndRun()
Assert-True ($run.State -eq [Breach.Core.GameState]::EndScreen) 'knockout ends the run'
Assert-True (-not $run.RegisterKill($false, 1)) 'no scoring after the run'

$room = [Breach.Gameplay.RoomState]::new()
$room.Activate(3)
Assert-True ($room.TryRegisterKill(0) -and -not $room.TryRegisterKill(0)) 'one death per enemy slot'
Assert-True (-not $room.IsRoomCleared) 'room stays locked while hostiles live'
Assert-True ($room.TryRegisterKill(1) -and $room.TryRegisterKill(2) -and $room.IsRoomCleared) 'room clears when all are dead'
Assert-True (-not $room.TryRegisterKill(3)) 'unknown slot rejected'
$room.Reset()
Assert-True (-not $room.IsActive -and $room.RemainingHostiles -eq 0) 'room reset'

for ($r = 0; $r -lt 4; $r++) {
    $fast = [Breach.Gameplay.EncounterPlan]::Build($r, $true)
    $safe = [Breach.Gameplay.EncounterPlan]::Build($r, $false)
    Assert-True ($fast.Length -gt $safe.Length -and $safe.Length -ge 3) "room $r SAFE has fewer hostiles than FAST"
    Assert-True ($fast.Length -le [Breach.Gameplay.EncounterPlan]::PoolPerArchetype * 3) "room $r fits the enemy pool"
    foreach ($kind in 0..2) { Assert-True (@($fast | Where-Object { [int]$_ -eq $kind }).Count -le [Breach.Gameplay.EncounterPlan]::PoolPerArchetype) "room $r archetype $kind fits pool" }
}
Write-Output 'Combat scoring, timer and encounter checks passed.'
