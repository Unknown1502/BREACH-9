$ErrorActionPreference = 'Stop'

$projectRoot = Resolve-Path (Join-Path $PSScriptRoot '..')
$runStatePath = Join-Path $projectRoot 'Assets\Scripts\Core\RunState.cs'
$leaderboardPath = Join-Path $projectRoot 'Assets\Scripts\Core\LeaderboardManager.cs'
$roomStatePath = Join-Path $projectRoot 'Assets\Scripts\Gameplay\RoomState.cs'
$gameManagerPath = Join-Path $projectRoot 'Assets\Scripts\Core\GameManager.cs'
$breachPath = Join-Path $projectRoot 'Assets\Scripts\Core\DualDoorBreach.cs'
$playerPath = Join-Path $projectRoot 'Assets\Scripts\Player\PlayerController.cs'
$uiPath = Join-Path $projectRoot 'Assets\Scripts\UI\UIManager.cs'
$readmePath = Join-Path $projectRoot 'README.md'

foreach ($requiredPath in @($runStatePath, $leaderboardPath, $roomStatePath)) {
    if (-not (Test-Path $requiredPath)) {
        throw "Phase 4 behavior test RED: required source is missing: $requiredPath"
    }
}

function Assert-True {
    param([bool] $Condition, [string] $Contract)
    if (-not $Condition) {
        throw "$Contract behavior check failed."
    }
}

function Assert-SourceContract {
    param([string] $Source, [string] $Pattern, [string] $Contract)
    if ($Source -notmatch $Pattern) {
        throw "$Contract source contract failed: expected pattern $Pattern"
    }
}

$temporaryRoot = Join-Path $PSScriptRoot ('.phase4-test-' + [Guid]::NewGuid().ToString('N'))
[void][System.IO.Directory]::CreateDirectory($temporaryRoot)

try {
    Add-Type -AssemblyName System.Runtime.Serialization
    Add-Type -Path @($roomStatePath, $runStatePath, $leaderboardPath) -ReferencedAssemblies @('System.Runtime.Serialization.dll', 'System.Xml.dll')

    $run = [Breach.Core.RunState]::new()
    Assert-True ($run.State -eq [Breach.Core.GameState]::Idle) 'new run begins idle'
    Assert-True ($run.StartRun()) 'idle run starts'
    Assert-True ($run.TimeRemaining -eq 60.0) 'run begins with 60 seconds'
    Assert-True (-not $run.SetEntryMultiplier(0.0)) 'invalid entry multiplier is rejected'
    $run.SetEntryMultiplier(2.0) | Out-Null
    $run.RegisterShot()
    Assert-True ($run.RecordTargetResolved([Breach.Gameplay.TargetType]::HostileDrone, $true, 120)) 'hostile resolution accepted'
    Assert-True ($run.TotalScore -eq 500 -and $run.Combo -eq 2 -and $run.BestCombo -eq 2) 'first FAST hostile scores against pre-increment combo'
    Assert-True ($run.TimeRemaining -eq 62.0) 'hostile grants two seconds'
    $run.RegisterShot()
    Assert-True ($run.RecordTargetResolved([Breach.Gameplay.TargetType]::HostileDrone, $true, 240)) 'second hostile resolution accepted'
    Assert-True ($run.TotalScore -eq 1500 -and $run.Combo -eq 3 -and $run.BestCombo -eq 3) 'combo multiplier increases on next hostile'
    Assert-True ([Math]::Abs($run.AverageReactionMs - 180.0) -lt 0.001) 'average reaction time is arithmetic mean'

    $run.RegisterShot()
    Assert-True ($run.RecordTargetResolved([Breach.Gameplay.TargetType]::FriendlyUnit, $false, 0)) 'friendly penalty resolution accepted'
    Assert-True ($run.Combo -eq 1 -and $run.FriendlyFireCount -eq 1 -and $run.TimeRemaining -eq 61.0) 'friendly breaks combo and removes three seconds'
    $run.RegisterShot()
    Assert-True ($run.RecordTargetResolved([Breach.Gameplay.TargetType]::HoloDecoy, $false, 0)) 'decoy penalty resolution accepted'
    Assert-True ($run.Combo -eq 1 -and $run.DecoyCount -eq 1 -and $run.TimeRemaining -eq 60.0) 'decoy breaks combo and removes one second'
    $run.RegisterShot()
    Assert-True ($run.RecordTargetResolved([Breach.Gameplay.TargetType]::DataCore, $true, 0)) 'DataCore counts as a valid hit'
    Assert-True ([Math]::Abs($run.AccuracyPercent - 60.0) -lt 0.001) 'accuracy counts valid targets against shots fired'
    Assert-True ($run.RegisterRoomCleared()) 'room clear accepted'
    Assert-True ($run.TotalScore -eq 2500 -and $run.RoomsCleared -eq 1 -and $run.TimeRemaining -eq 63.0) 'room clear earns multiplier bonus and three seconds'
    Assert-True (-not $run.RegisterRoomCleared()) 'duplicate room clear is rejected before next entry'

    $run.Tick(63.0, $false)
    Assert-True ($run.State -eq [Breach.Core.GameState]::EndScreen -and $run.TimeRemaining -eq 0.0) 'timer expiry enters end screen at zero'
    $run.Tick(10.0, $false)
    Assert-True ($run.EndScreenSecondsRemaining -eq 5.0) 'end-screen auto-reset countdown uses elapsed seconds'
    $run.Tick(0.1, $true)
    Assert-True ($run.EndScreenSecondsRemaining -eq 15.0) 'input restarts inactivity countdown'
    $run.Tick(15.0, $false)
    Assert-True ($run.State -eq [Breach.Core.GameState]::Idle -and $run.TotalScore -eq 0 -and $run.RoomsCleared -eq 0) 'inactivity returns to clean idle state'

    $run.StartRun() | Out-Null
    $run.SetEntryMultiplier(1.0) | Out-Null
    $run.RegisterShot()
    $run.RecordTargetResolved([Breach.Gameplay.TargetType]::HostileDrone, $true, 75) | Out-Null
    $run.Reset()
    Assert-True ($run.State -eq [Breach.Core.GameState]::Idle -and $run.TimeRemaining -eq 0.0 -and $run.Combo -eq 1) 'manual reset clears the full run'
    for ($cycle = 0; $cycle -lt 4; $cycle++) {
        Assert-True ($run.StartRun()) "replay cycle $cycle starts"
        $run.Tick(1.0, $false)
        $run.Reset()
        Assert-True ($run.State -eq [Breach.Core.GameState]::Idle -and $run.BestCombo -eq 1) "replay cycle $cycle leaves no prior stats"
    }

    $run.StartRun() | Out-Null
    $run.SetEntryMultiplier(1.0) | Out-Null
    $run.RegisterShot()
    $run.RecordTargetResolved([Breach.Gameplay.TargetType]::HostileDrone, $true, 50) | Out-Null
    Assert-True ($run.TotalScore -eq 250 -and $run.TimeRemaining -eq 62.0) 'SAFE hostile uses 1x and still grants two seconds'
    Assert-True ($run.RegisterRoomCleared() -and $run.TotalScore -eq 750 -and $run.TimeRemaining -eq 65.0) 'SAFE room-clear bonus uses 1x'
    $run.Reset()

    $run.StartRun() | Out-Null
    $run.SetEntryMultiplier(2.0) | Out-Null
    $run.Tick(58.0, $false)
    $run.RegisterShot()
    $run.RecordTargetResolved([Breach.Gameplay.TargetType]::FriendlyUnit, $false, 0) | Out-Null
    Assert-True ($run.State -eq [Breach.Core.GameState]::EndScreen -and $run.TimeRemaining -eq 0.0 -and $run.FriendlyFireCount -eq 1) 'penalty at timer boundary ends run without negative time'
    $run.Reset()

    $boardPath = Join-Path $temporaryRoot 'leaderboard.json'
    $board = [Breach.Core.LeaderboardManager]::new($boardPath)
    Assert-True ($board.GetTopEntries().Count -eq 0) 'missing leaderboard loads as empty'
    for ($score = 1; $score -le 12; $score++) {
        Assert-True ($board.SaveRun('a1b', $score * 100, 1000 - $score, $score % 4)) "leaderboard save $score"
    }
    $top = $board.GetTopEntries()
    $savedJson = [System.IO.File]::ReadAllText($boardPath)
    Assert-True ($top.Count -eq 10) 'leaderboard is limited to ten entries'
    Assert-True ($top[0].score -eq 1200 -and $top[9].score -eq 300) 'leaderboard sorts scores descending and removes lowest runs'
    Assert-True ($top[0].playerTag -eq 'A1B' -and -not [string]::IsNullOrWhiteSpace($top[0].timestamp)) 'leaderboard normalizes initials and stores timestamp'
    foreach ($jsonField in @('playerTag', 'score', 'avgReactionMs', 'roomsCleared', 'timestamp')) {
        Assert-True ($savedJson.Contains('"' + $jsonField + '"')) "leaderboard JSON contains required field $jsonField"
    }
    $top[0].score = 0
    Assert-True ($board.GetTopEntries()[0].score -eq 1200) 'leaderboard returns an isolated snapshot'

    foreach ($corruptJson in @('{ broken json', '[]', '{"entries":[{"score":"not-a-number"}]}')) {
        [System.IO.File]::WriteAllText($boardPath, $corruptJson)
        Assert-True ($board.GetTopEntries().Count -eq 0) "corrupted JSON recovers as empty leaderboard: $corruptJson"
    }
    Assert-True ($board.SaveRun('C9F', 2500, 333, 2)) 'save succeeds after corruption recovery'
    $recovered = $board.GetTopEntries()
    Assert-True ($recovered.Count -eq 1 -and $recovered[0].score -eq 2500 -and $recovered[0].playerTag -eq 'C9F') 'recovered board persists new run'
    $defaultBoard = [Breach.Core.LeaderboardManager]::new((Join-Path $temporaryRoot 'initials.json'))
    Assert-True ($defaultBoard.SaveRun('!', 50, 100, 1) -and $defaultBoard.GetTopEntries()[0].playerTag -eq 'C9F') 'invalid initials fall back to arcade default'

    Write-Output 'Phase 4 RunState and leaderboard behavior checks passed.'

    foreach ($requiredPath in @($gameManagerPath, $breachPath, $playerPath, $uiPath, $readmePath)) {
        if (-not (Test-Path $requiredPath)) {
            throw "Phase 4 integration contract blocked: required source is missing: $requiredPath"
        }
    }

    $runSource = [System.IO.File]::ReadAllText($runStatePath)
    $leaderboardSource = [System.IO.File]::ReadAllText($leaderboardPath)
    $gameManagerSource = [System.IO.File]::ReadAllText($gameManagerPath)
    $breachSource = [System.IO.File]::ReadAllText($breachPath)
    $playerSource = [System.IO.File]::ReadAllText($playerPath)
    $uiSource = [System.IO.File]::ReadAllText($uiPath)
    $weaponSource = [System.IO.File]::ReadAllText((Join-Path $projectRoot 'Assets\Scripts\Player\PlayerWeapon.cs'))
    $readmeSource = [System.IO.File]::ReadAllText($readmePath)

    Assert-SourceContract $runSource 'enum\s+GameState\s*\{[^}]*Idle[^}]*Playing[^}]*EndScreen' 'R1 run-state modes'
    Assert-SourceContract $leaderboardSource 'GetTopEntries\s*\(' 'R3 spectator-readable leaderboard'
    Assert-SourceContract $leaderboardSource 'MaximumEntries\s*=\s*10' 'R3 Top 10 bound'
    Assert-SourceContract $gameManagerSource 'OnEnable\s*\(' 'R2 subscriptions start with component enable'
    Assert-SourceContract $gameManagerSource 'OnDisable\s*\(' 'R2 subscriptions end with component disable'
    Assert-SourceContract $gameManagerSource 'OnRoomCleared\s*\+=' 'R1 once-only room award hook'
    Assert-SourceContract $gameManagerSource 'OnRoomCleared\s*-=' 'R2 room event is unsubscribed'
    Assert-SourceContract $gameManagerSource 'OnEnemyKilled\s*-=' 'R2 kill event is unsubscribed'
    Assert-SourceContract $gameManagerSource 'OnBreachStarted\s*-=' 'R2 breach-start event is unsubscribed'
    Assert-SourceContract $gameManagerSource 'OnBreachComplete\s*-=' 'R2 breach-complete event is unsubscribed'
    Assert-SourceContract $gameManagerSource 'OnPulseFired\s*-=' 'R2 shot event is unsubscribed'
    Assert-SourceContract $gameManagerSource 'Application\.persistentDataPath' 'R3 leaderboard uses local persistent storage'
    Assert-SourceContract $breachSource 'OnBreachStarted' 'R1 accepted entry starts the timer'
    Assert-SourceContract $breachSource 'EntryInputEnabled' 'R2 result screen gates door choices'
    Assert-SourceContract $breachSource 'BindDoorway' 'R1 room turnover prepares another breach'
    Assert-SourceContract $weaponSource '(?s)OnPulseFired\(\);.*?Ray\s+ray' 'R1 shots register before hitscan resolution'
    Assert-SourceContract $weaponSource 'CanShoot' 'R2 non-playing states suppress shots'
    Assert-SourceContract $uiSource 'TextMeshProUGUI' 'R1 high-contrast TMP HUD'
    Assert-SourceContract $uiSource 'TMP_InputField' 'R3 initials entry'
    Assert-SourceContract $uiSource 'BuildLeaderboardText\(3\)' 'R1 idle preview is Top 3 (booth attract screen)'
    Assert-SourceContract $uiSource 'BuildLeaderboardText\(LeaderboardManager\.MaximumEntries\)' 'R3 end-screen leaderboard is Top 10'
    Assert-SourceContract $readmeSource '## Screens and HUD' 'R1-R3 UI documentation'
    Assert-SourceContract $readmeSource 'persistentDataPath' 'R3 local leaderboard location documentation'
}
finally {
    if (Test-Path $temporaryRoot) {
        Remove-Item -LiteralPath $temporaryRoot -Recurse -Force
    }
}