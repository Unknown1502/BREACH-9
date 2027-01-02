$ErrorActionPreference = 'Stop'

# Static source checks only. Behaviour is covered by the PlayMode tests in Assets/Tests/PlayMode/BoothTests.cs.
$projectRoot = Resolve-Path (Join-Path $PSScriptRoot '..')
$scripts = Get-ChildItem (Join-Path $projectRoot 'Assets\Scripts') -Recurse -Filter *.cs

foreach ($file in $scripts) {
    $source = [System.IO.File]::ReadAllText($file.FullName)
    if ($source -match 'UnityWebRequest|System\.Net|HttpClient|WebSocket|\bWWW\b|Application\.OpenURL') {
        throw "$($file.Name) uses the network: the booth must run offline."
    }
}

$booth = $scripts | Where-Object { $_.DirectoryName -like '*\Booth' }
if (-not $booth) {
    throw 'Booth scripts are missing.'
}

foreach ($file in $booth) {
    $source = [System.IO.File]::ReadAllText($file.FullName)
    # Every event joined has to be left again, or a second visit would count twice.
    foreach ($match in [regex]::Matches($source, '([\w\.]*\.On\w+)\s*\+=\s*(\w+)\s*;')) {
        $leave = [regex]::Escape($match.Groups[1].Value) + '\s*-=\s*' + $match.Groups[2].Value + '\s*;'
        if ($source -notmatch $leave) {
            throw "$($file.Name) never unsubscribes $($match.Groups[2].Value) from $($match.Groups[1].Value)."
        }
    }

    if ($source -match 'RegisterKill|RegisterHit|SetEntryMultiplier|TotalScore\s*\+=') {
        throw "$($file.Name) reaches into scoring; bonuses go through GameManager.AwardContractBonus."
    }
}

Write-Output 'Booth static contracts passed: offline, subscriptions paired, scoring untouched.'
