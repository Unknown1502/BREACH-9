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

# The written-down settings have to equal the defaults in the code, which is what a fresh clone gets.
foreach ($pair in @(@('GameFeel', 33), @('BoothAudio', 14))) {
    $name = $pair[0]
    $code = [System.IO.File]::ReadAllText((Join-Path $projectRoot "Assets\Scripts\Core\${name}Settings.cs"))
    $values = (Get-Content (Join-Path $projectRoot "Docs\$name.booth.json") -Raw | ConvertFrom-Json).values
    $fields = [regex]::Matches($code, 'public (?:float|int|bool) (\w+) = ([\w.]+);')
    if ($fields.Count -ne $pair[1] -or @($values.PSObject.Properties).Count -ne $pair[1]) {
        throw "$name should hold $($pair[1]) settings: the code has $($fields.Count), Docs\$name.booth.json $(@($values.PSObject.Properties).Count)."
    }

    foreach ($field in $fields) {
        $setting = $field.Groups[1].Value
        $default = $field.Groups[2].Value -replace '(?<=\d)f$', ''
        if ($default -eq 'true' -or $default -eq 'false') {
            $same = $values.$setting -eq ($default -eq 'true')
        }
        else {
            $same = $null -ne $values.$setting -and [double]$values.$setting -eq [double]::Parse($default, [cultureinfo]::InvariantCulture)
        }

        if (-not $same) {
            throw "$setting is $default in ${name}Settings.cs but $($values.$setting) in Docs\$name.booth.json."
        }
    }
}

Write-Output 'Booth static contracts passed: offline, subscriptions paired, scoring untouched, 33 + 14 settings as written down.'
