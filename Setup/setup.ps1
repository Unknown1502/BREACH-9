# Turns a fresh clone into a playable build.
#   powershell -ExecutionPolicy Bypass -File Setup\setup.ps1 -Quaternius <folder with the two unpacked downloads>
# Needs Unity 2022.3.62f3 with Windows build support. Nothing is downloaded; see README.md for the two free packs.
param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe',
    [string]$Quaternius = '',
    [switch]$SceneOnly
)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
if (-not (Test-Path -LiteralPath $Unity)) { throw "Unity 2022.3.62f3 was not found at '$Unity'. Pass its path with -Unity." }

# The exact files the game was built and tested with.
$files = @(
    @{ Path = 'UniversalAnimationLibrary\UAL1_Standard.fbx'; Hash = '21b32d912da3cb93426d974fb945e86f5b2e86970acd2ce89905e0fbf9f1dcc2' }
    @{ Path = 'UniversalAnimationLibrary\License.txt'; Hash = '6d01f55c6e4c49a2c9963e147e561945ae2c83958c8ca667d90a6bffdbfac061' }
    @{ Path = 'UniversalBaseCharacters\Superhero_Male_FullBody.fbx'; Hash = '79344418d754a59730b79d1874752e9592143db34abe8adf138fa9a92a4768e9' }
    @{ Path = 'UniversalBaseCharacters\T_Superhero_Male_Ligh.png'; Hash = '419f96dbb8811511e2d515bcdabc085ff2f219ec7b8b4e91050a84cba6888fe9' }
    @{ Path = 'UniversalBaseCharacters\T_Superhero_Male_Normal.png'; Hash = '9b25cf9200216eb754b79cf4c63b5380c419780788322f3c57cdd2b3e02679a6' }
    @{ Path = 'UniversalBaseCharacters\T_Eye_Brown.png'; Hash = 'd08e3356a83211bc6ca21fe3a8e39f4b5c1a3b8f85457fc2c0fb57be09935025' }
    @{ Path = 'UniversalBaseCharacters\License_Standard.txt'; Hash = '0f4beaf0fe360a7732e58bbe3dbf60a2422367fbea60cb9ea4add968f383268e' }
)
$target = Join-Path $project 'Assets\ThirdParty\Quaternius'
$missing = @()
foreach ($file in $files) {
    $to = Join-Path $target $file.Path
    if ((Test-Path -LiteralPath $to) -and (Get-FileHash -LiteralPath $to -Algorithm SHA256).Hash -eq $file.Hash) { continue }
    $found = $null
    if ($Quaternius) {
        # The packs hold several files with the same name, so the contents decide.
        $kind = '*' + [IO.Path]::GetExtension($file.Path)
        $found = Get-ChildItem -LiteralPath $Quaternius -Recurse -File -Filter $kind |
            Where-Object { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash -eq $file.Hash } | Select-Object -First 1
    }
    if (-not $found) { $missing += $file.Path; continue }
    New-Item -ItemType Directory -Force (Split-Path $to -Parent) | Out-Null
    Copy-Item -LiteralPath $found.FullName -Destination $to -Force
}
if ($missing) {
    throw ("These free Quaternius files are missing, or are a different version from the one tested:`n  " + ($missing -join "`n  ") +
        "`nDownload and unpack both Standard packs (see README.md), then pass their folder with -Quaternius.")
}
'Third-party files: present and identical to the tested versions.'

function Invoke-Unity([string]$What, [string[]]$Arguments) {
    "$What ..."
    $log = Join-Path $project ("Logs\setup-" + ($What -replace '\W+', '-').ToLower() + '.log')
    New-Item -ItemType Directory -Force (Split-Path $log -Parent) | Out-Null
    $all = @('-batchmode', '-projectPath', "`"$project`"", '-logFile', "`"$log`"") + $Arguments
    $run = Start-Process -FilePath $Unity -ArgumentList $all -PassThru -WindowStyle Hidden
    $run.WaitForExit()
    if ($run.ExitCode -ne 0) { throw "$What failed (exit code $($run.ExitCode)). See $log" }
}

if (-not (Test-Path (Join-Path $project 'Assets\TextMesh Pro\Resources'))) {
    Invoke-Unity 'First import' @('-quit')
    $package = Get-ChildItem (Join-Path $project 'Library\PackageCache') -Directory -Filter 'com.unity.textmeshpro@*' |
        ForEach-Object { Join-Path $_.FullName 'Package Resources\TMP Essential Resources.unitypackage' } | Select-Object -First 1
    Invoke-Unity 'Text resources' @('-quit', '-importPackage', "`"$package`"")
}
Invoke-Unity 'Build scene' @('-quit', '-executeMethod', 'Breach.EditorTools.BreachSceneBuilder.Build')
if (-not $SceneOnly) {
    Invoke-Unity 'Build game' @('-quit', '-executeMethod', 'Breach.EditorTools.BreachBuild.Windows')
    'Done. Start the game with Builds\BREACH-9\Play BREACH-9 (720p).bat'
}
