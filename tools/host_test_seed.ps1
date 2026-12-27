<#
.SYNOPSIS
    Generates a single-player Risk of Rain 2 Challenges seed and hosts it locally.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Slot Player -Goal 2

.EXAMPLE
    # Extra options as "name: value", separated by semicolons
    powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Options "starting_survivors: random_single; dlc_survivors_of_the_void: true"

.EXAMPLE
    # Host an existing seed again (progress is kept in the .apsave next to the zip)
    powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Seed tools\.seeds\<folder>\output\AP_<seed>.zip
#>
param(
    [string]$Slot = "Player",
    [ValidateRange(0, 21)][int]$Goal = 2,
    [int]$Port = 38281,
    [string]$Seed = "",
    [string[]]$Options = @(),
    [switch]$NoHost,
    [string]$ArchipelagoDir = ""
)
$ErrorActionPreference = "Stop"

$Repo = Split-Path -Parent $PSScriptRoot
if (-not $ArchipelagoDir) { $ArchipelagoDir = Join-Path (Split-Path -Parent $Repo) "Archipelago" }
$Python = Join-Path $ArchipelagoDir ".venv\Scripts\python.exe"
if (-not (Test-Path $Python)) { throw "Archipelago source checkout with .venv not found at $ArchipelagoDir" }
if (-not (Test-Path (Join-Path $ArchipelagoDir "worlds\ror2_challenges"))) {
    throw "worlds\ror2_challenges is missing in $ArchipelagoDir; see docs/development.md for the junction command"
}
# Resolve -Seed here, while a relative path still means the folder it was typed in.
if ($Seed) {
    $zip = Get-Item (Resolve-Path $Seed)
    if (-not $PSBoundParameters.ContainsKey("Slot")) {
        # A seed this script made has its player YAML in players\ beside output\; use its slot name.
        $players = @(Get-ChildItem (Join-Path (Split-Path -Parent $zip.DirectoryName) "players\*.yaml") -ErrorAction SilentlyContinue)
        $nameLine = if ($players.Count -eq 1) { Get-Content $players[0].FullName | Where-Object { $_ -match "^name:\s*(\S.*)$" } | Select-Object -First 1 }
        $Slot = if ($nameLine -match "^name:\s*(\S.*)$") { $Matches[1].Trim() } else { "<slot name>" }
    }
}

Push-Location $ArchipelagoDir
try {
    if (-not $Seed) {
        $work = Join-Path $Repo ("tools\.seeds\" + (Get-Date -Format "yyyyMMdd-HHmmss"))
        New-Item -ItemType Directory -Force (Join-Path $work "players"), (Join-Path $work "output") | Out-Null
        # -Goal sets goal_survivor_wins; an entry in -Options with the same name (or any repeated
        # option) wins over earlier values, so the YAML never has duplicate keys.
        $settings = [ordered]@{ "goal_survivor_wins" = "$Goal" }
        foreach ($option in ($Options -split ";")) {
            if (-not $option.Trim()) { continue }
            $name, $value = $option.Split(":", 2)
            if ($null -eq $value) { throw "Option '$($option.Trim())' must look like 'name: value'" }
            $settings[$name.Trim()] = $value.Trim()
        }
        $yaml = "name: $Slot`ngame: Risk of Rain 2 Challenges`nRisk of Rain 2 Challenges:`n"
        foreach ($entry in $settings.GetEnumerator()) { $yaml += "  $($entry.Key): $($entry.Value)`n" }
        [IO.File]::WriteAllText((Join-Path $work "players\$Slot.yaml"), $yaml, (New-Object Text.UTF8Encoding $false))

        & $Python Generate.py --player_files_path (Join-Path $work "players") --outputpath (Join-Path $work "output")
        if ($LASTEXITCODE -ne 0) { throw "Generation failed" }
        $zip = Get-ChildItem (Join-Path $work "output\AP_*.zip") | Select-Object -First 1
        Write-Host ""
        Write-Host "Seed:    $($zip.FullName)"
        Write-Host "Spoiler: inside the zip (AP_*_Spoiler.txt), if you want to peek"
    }

    Write-Host ""
    Write-Host "In game (profile 'Archipelago'), open the console with Ctrl+Alt+`` and run:"
    Write-Host "    ap_connect localhost:$Port $Slot"
    Write-Host ""
    if ($NoHost) { return }
    Write-Host "Hosting on port $Port. Leave this window open while playing; Ctrl+C stops the server."
    $portArgument = if ($Port -ne 38281) { " -Port $Port" }
    Write-Host "To host this seed again later (your progress is kept):"
    Write-Host "    powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Seed `"$($zip.FullName)`"$portArgument"
    & $Python MultiServer.py $zip.FullName --port $Port
}
finally {
    Pop-Location
}
