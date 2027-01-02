$ErrorActionPreference = 'Stop'

$projectRoot = Resolve-Path (Join-Path $PSScriptRoot '..')
$synthPath = Join-Path $projectRoot 'Assets\Scripts\Feedback\ProceduralAudioSynth.cs'
$dailyPath = Join-Path $projectRoot 'Assets\Scripts\Feedback\DailyReactionTracker.cs'
$feedbackPath = Join-Path $projectRoot 'Assets\Scripts\Feedback\FeedbackManager.cs'
$spectatorPath = Join-Path $projectRoot 'Assets\Scripts\Booth\SpectatorDisplayController.cs'
$breachPath = Join-Path $projectRoot 'Assets\Scripts\Core\DualDoorBreach.cs'
$gameManagerPath = Join-Path $projectRoot 'Assets\Scripts\Core\GameManager.cs'
$playerPath = Join-Path $projectRoot 'Assets\Scripts\Player\PlayerWeapon.cs'
$targetPath = Join-Path $projectRoot 'Assets\Scripts\Enemies\Actor.cs'
$roomPath = Join-Path $projectRoot 'Assets\Scripts\Gameplay\RoomManager.cs'
$readmePath = Join-Path $projectRoot 'README.md'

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

foreach ($requiredPath in @($synthPath, $dailyPath, $feedbackPath, $spectatorPath)) {
    if (-not (Test-Path $requiredPath)) {
        throw "Phase 5 behavior test RED: required source is missing: $requiredPath"
    }
}

$temporaryRoot = Join-Path $PSScriptRoot ('.phase5-test-' + [Guid]::NewGuid().ToString('N'))
[void][System.IO.Directory]::CreateDirectory($temporaryRoot)

try {
    Add-Type -AssemblyName System.Runtime.Serialization
    Add-Type -Path @($synthPath, $dailyPath) -ReferencedAssemblies @('System.Runtime.Serialization.dll', 'System.Xml.dll')

    $cues = [Enum]::GetValues([Breach.Feedback.AudioCue])
    Assert-True ($cues.Count -ge 6) 'synth provides the required feedback cue set'
    foreach ($cue in $cues) {
        $samples = [Breach.Feedback.ProceduralAudioSynth]::CreateSamples($cue, 8000)
        $again = [Breach.Feedback.ProceduralAudioSynth]::CreateSamples($cue, 8000)
        Assert-True ($samples.Length -gt 1000) "$cue fallback sample duration is nontrivial"
        Assert-True ($samples.Length -eq $again.Length) "$cue generation is deterministic"
        $nonZero = $false
        foreach ($sample in $samples) {
            Assert-True ([float]::IsNaN($sample) -eq $false -and [float]::IsInfinity($sample) -eq $false) "$cue samples are finite"
            Assert-True ([Math]::Abs($sample) -le 1.0) "$cue samples are bounded"
            if ([Math]::Abs($sample) -gt 0.0001) { $nonZero = $true }
        }
        Assert-True $nonZero "$cue fallback is audible"
    }
    $thump = [Breach.Feedback.ProceduralAudioSynth]::CreateSamples([Breach.Feedback.AudioCue]::DoorBreach, 8000)
    $pop = [Breach.Feedback.ProceduralAudioSynth]::CreateSamples([Breach.Feedback.AudioCue]::HostileNeutralized, 8000)
    $differentCue = $false
    for ($sampleIndex = 0; $sampleIndex -lt [Math]::Min($thump.Length, $pop.Length); $sampleIndex++) {
        if ($thump[$sampleIndex] -ne $pop[$sampleIndex]) {
            $differentCue = $true
            break
        }
    }
    Assert-True $differentCue 'different cues have different synthesized waveforms'

    $dailyPathForTest = Join-Path $temporaryRoot 'daily-reaction.json'
    $daily = [Breach.Feedback.DailyReactionTracker]::new($dailyPathForTest)
    $today = [DateTime]::new(2026, 12, 26, 10, 0, 0)
    $tomorrow = $today.AddDays(1)
    Assert-True ($daily.GetBestReactionMs($today) -eq -1) 'missing daily record reads empty'
    Assert-True ($daily.RecordReaction(125, $today)) 'first daily reaction is recorded'
    Assert-True ($daily.RecordReaction(82, $today)) 'faster daily reaction replaces prior best'
    Assert-True (-not $daily.RecordReaction(140, $today)) 'slower daily reaction does not replace best'
    Assert-True (-not $daily.RecordReaction(-1, $today)) 'invalid daily reaction is rejected'
    Assert-True ($daily.GetBestReactionMs($today) -eq 82) 'daily best is minimum reaction time'
    Assert-True ($daily.GetBestReactionMs($tomorrow) -eq -1) 'local date rollover hides yesterday best'
    $dailyReloaded = [Breach.Feedback.DailyReactionTracker]::new($dailyPathForTest)
    Assert-True ($dailyReloaded.GetBestReactionMs($today) -eq 82) 'daily best persists across tracker instances'
    [System.IO.File]::WriteAllText($dailyPathForTest, '{ corrupted')
    Assert-True ($dailyReloaded.GetBestReactionMs($today) -eq -1) 'corrupt daily data recovers as empty'
    Assert-True ($dailyReloaded.RecordReaction(91, $today) -and $dailyReloaded.GetBestReactionMs($today) -eq 91) 'corrupt daily data can be replaced safely'
    $zeroDaily = [Breach.Feedback.DailyReactionTracker]::new((Join-Path $temporaryRoot 'zero-reaction.json'))
    Assert-True ($zeroDaily.RecordReaction(0, $today) -and $zeroDaily.GetBestReactionMs($today) -eq 0) 'zero-millisecond reaction remains a valid recorded result'

    foreach ($requiredPath in @($breachPath, $gameManagerPath, $playerPath, $targetPath, $roomPath, $readmePath)) {
        if (-not (Test-Path $requiredPath)) {
            throw "Phase 5 integration contract blocked: required source is missing: $requiredPath"
        }
    }

    $synthSource = [System.IO.File]::ReadAllText($synthPath)
    $dailySource = [System.IO.File]::ReadAllText($dailyPath)
    $feedbackSource = [System.IO.File]::ReadAllText($feedbackPath)
    $spectatorSource = [System.IO.File]::ReadAllText($spectatorPath)
    $breachSource = [System.IO.File]::ReadAllText($breachPath)
    $gameManagerSource = [System.IO.File]::ReadAllText($gameManagerPath)
    $playerSource = [System.IO.File]::ReadAllText($playerPath)
    $targetSource = [System.IO.File]::ReadAllText($targetPath)
    $roomSource = [System.IO.File]::ReadAllText($roomPath)
    $readmeSource = [System.IO.File]::ReadAllText($readmePath)

    Assert-SourceContract $feedbackSource 'AudioClip\.Create' 'fallback audio is synthesized without imported assets'
    Assert-SourceContract $feedbackSource '(?s)voice\.pitch\s*=\s*cue\s*==\s*AudioCue\.HostileNeutralized.*?combo' 'hostile cue pitch depends on combo'
    Assert-SourceContract $feedbackSource 'ParticleSystem' 'impact bursts use a particle pool'
    Assert-SourceContract $feedbackSource 'Texture2D' 'vignette is generated locally'
    Assert-SourceContract $feedbackSource 'OnEnable\s*\(' 'feedback subscriptions are lifecycle-bound'
    Assert-SourceContract $feedbackSource 'OnDisable\s*\(' 'feedback subscriptions are lifecycle-bound'
    Assert-SourceContract $feedbackSource 'OnBreachStarted\s*\+=' 'breach cue subscribes to accepted entry'
    Assert-SourceContract $feedbackSource 'OnBreachStarted\s*-=' 'breach cue unsubscribes'
    Assert-SourceContract $feedbackSource 'OnSlowMotionEntered\s*\+=' 'slow-motion enter cue subscribes'
    Assert-SourceContract $feedbackSource 'OnSlowMotionExited\s*\+=' 'slow-motion exit cue subscribes'
    Assert-SourceContract $feedbackSource 'OnAcceptedTargetImpact\s*\+=' 'target feedback subscribes to accepted impacts'
    Assert-SourceContract $feedbackSource 'OnAcceptedTargetImpact\s*-=' 'target feedback unsubscribes'
    Assert-SourceContract $feedbackSource 'OnTimeFeedback\s*-=' 'time feedback unsubscribes'
    Assert-SourceContract $feedbackSource 'RequestHitStop\(' 'hostile feedback requests time freeze from breach owner'
    Assert-True ($feedbackSource -notmatch 'Time\.timeScale\s*=') 'feedback does not write global time scale'
    Assert-SourceContract $breachSource 'Time\.unscaledDeltaTime' 'hit-stop duration uses unscaled time'
    Assert-SourceContract $breachSource 'RequestHitStop\(' 'breach controller exposes hit-stop request'
    Assert-SourceContract $breachSource 'CancelHitStop\(' 'feedback disable can safely release hit-stop'
    Assert-SourceContract $breachSource '(?s)ResetBreach\(\).*?_hitStopRemaining\s*=\s*0f.*?Time\.timeScale\s*=\s*1f' 'reset cancels hit-stop and restores time'
    Assert-SourceContract $playerSource 'new\s+DamageInfo\([^;]*hit\.point' 'hitscan forwards exact impact position'
    Assert-SourceContract $targetSource 'ApplyDamage\(DamageInfo\s+info\)' 'character accepts impact position'
    Assert-SourceContract $roomSource 'OnEnemyKilled\(actor,\s*info' 'room manager forwards the confirmed death'
    Assert-SourceContract $gameManagerSource 'OnAcceptedTargetImpact' 'game manager publishes scored accepted impacts'
    Assert-SourceContract $gameManagerSource 'DailyReactionTracker' 'daily reaction best is tracked persistently'
    Assert-SourceContract $gameManagerSource 'RefreshDailyReactionDate' 'daily reaction cache rolls over at midnight'
    Assert-SourceContract $gameManagerSource '(?s)HandleBreachReset\(\).*?VFXPool\.Instance\.Clear\(\)' 'reset clears pooled impact effects'
    Assert-SourceContract $dailySource 'DateTime\.Now|localDate' 'daily tracker keys records by local calendar date'
    Assert-SourceContract $spectatorSource 'ApplyDisplays\(Display\.displays\.Length\)' 'spectator checks for a second display'
    Assert-SourceContract $spectatorSource 'count\s*>\s*1' 'one display never gets the full broadcast by itself'
    Assert-SourceContract $spectatorSource 'targetDisplay\s*=\s*_second\s*\?\s*1\s*:\s*0' 'spectator canvas routes to display two'
    Assert-SourceContract $spectatorSource 'GetTopEntries\(' 'spectator displays the offline records'
    Assert-SourceContract $spectatorSource 'LIVE BREACH IN PROGRESS' 'spectator live status is booth-readable'
    Assert-SourceContract $spectatorSource 'NEXT CHALLENGER READY' 'spectator idle status is booth-readable'
    Assert-SourceContract $spectatorSource 'OnLeaderboardChanged\s*\+=' 'spectator refreshes after a leaderboard save'
    Assert-SourceContract $spectatorSource 'OnLeaderboardChanged\s*-=' 'spectator save subscription is removed'
    Assert-SourceContract $readmeSource '## Feedback and spectator display' 'feedback setup is documented'
    Assert-SourceContract $readmeSource 'AudioSource' 'audio wiring and fallback behavior are documented'
    Assert-SourceContract $readmeSource 'second display Canvas' 'spectator second-monitor setup is documented'

    Write-Output 'Phase 5 synthesis, daily-best persistence, and integration contracts passed.'
}
finally {
    if (Test-Path $temporaryRoot) {
        Remove-Item -LiteralPath $temporaryRoot -Recurse -Force
    }
}