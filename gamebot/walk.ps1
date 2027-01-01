#requires -Version 5.1
<#
.SYNOPSIS
    Walk the Tyranny party toward a world (x,z) target using bridge state +
    walkgrid + screenshot passability (green = image & navmesh agree walkable)
    and real left-click movement.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\walk.ps1 -TargetX 10 -TargetZ 25 -MaxClicks 20
#>
param(
    [Parameter(Mandatory)][double]$TargetX,
    [Parameter(Mandatory)][double]$TargetZ,
    [double]$StopDistance = 6.0,
    [int]$MaxClicks = 25,
    [int]$Step = 40,
    [double]$MinClickDist = 110,
    [double]$MaxClickDist = 430,
    [int]$WaitMs = 3600,
    [switch]$NoClick,
    [switch]$NoImageFilter
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'GameBot.psm1') -Force -DisableNameChecking
Import-Module (Join-Path $PSScriptRoot 'Passability.psm1') -Force -DisableNameChecking

$shotsDir = Join-Path $PSScriptRoot 'shots'
New-Item -ItemType Directory -Force -Path $shotsDir | Out-Null

function Parse-Pos([string]$s) {
    if (-not $s) { return $null }
    $p = $s -split ','
    if ($p.Count -lt 3) { return $null }
    [pscustomobject]@{ X = [double]$p[0]; Y = [double]$p[1]; Z = [double]$p[2] }
}

$failed = New-Object System.Collections.ArrayList

for ($click = 1; $click -le $MaxClicks; $click++) {
    $st = Invoke-GBBridge -Command 'state'
    if (-not $st.ok -or -not $st.hasPlayer) { throw 'No live player state.' }
    if ($st.inCombat) { Write-Host "Combat started at click $click - stopping walk."; return }
    $pp = Parse-Pos $st.playerPosition
    $dx = $TargetX - $pp.X
    $dz = $TargetZ - $pp.Z
    $dist = [math]::Sqrt($dx * $dx + $dz * $dz)
    Write-Host ("[{0}] pos=({1:0.0},{2:0.0}) target=({3:0.0},{4:0.0}) dist={5:0.0}" -f $click, $pp.X, $pp.Z, $TargetX, $TargetZ, $dist)
    if ($dist -le $StopDistance) { Write-Host "Reached target area."; return }
    $ux = $dx / $dist; $uz = $dz / $dist

    Invoke-GBBridge -Command 'focus_camera' | Out-Null
    Start-Sleep -Milliseconds 350
    $wg = Invoke-GBBridge -Command ("walkgrid " + $Step)
    if (-not $wg.ok) { throw "walkgrid failed: $($wg.error)" }

    # world point lookup keyed by cell centre
    $world = @{}
    foreach ($c in $wg.cells) { $world["$($c.x),$($c.y)"] = $c.p }
    $bridgeCells = [string[]]@($wg.cells | ForEach-Object { "$($_.x),$($_.y)" })

    # image passability cross-check (green = classifier says walkable & bridge walkable)
    $green = @{}
    if (-not $NoImageFilter) {
        $shot = Join-Path $shotsDir 'walk-view.png'
        if (Test-Path $shot) { Remove-Item $shot -Force -ErrorAction SilentlyContinue }
        Invoke-GBBridge -Command ("screenshot " + ($shot -replace '\\', '/')) | Out-Null
        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        while ($sw.Elapsed.TotalMilliseconds -lt 2500 -and -not (Test-Path $shot)) { Start-Sleep -Milliseconds 100 }
        if (Test-Path $shot) {
            Start-Sleep -Milliseconds 150
            try {
                $res = [GameBotPass.Analyzer]::Analyze($shot, '', $Step, 'tyranny', $bridgeCells, 683, 384)
                foreach ($c in $res.Cells) {
                    if ($c.Label -eq 1 -and $c.Bridge) { $green["$($c.X + [int]($Step / 2)),$($c.Y + [int]($Step / 2))"] = $true }
                }
            } catch { Write-Warning "passability analyze failed: $($_.Exception.Message)" }
        }
    }
    $useGreen = $green.Count -gt 0

    # avoid clicking on NPCs (starts conversations) and hostiles (starts attacks)
    $avoid = New-Object System.Collections.ArrayList
    try {
        $np = Invoke-GBBridge -Command 'npcs'
        foreach ($n in $np.npcs) {
            if ($n.name -match '^(Comp_|Player_NewCharacter)') { continue }
            $pos = Parse-Pos $n.position
            if ($pos) { [void]$avoid.Add($pos) }
        }
    } catch { }
    try {
        $cb = Invoke-GBBridge -Command 'combatants'
        foreach ($e in $cb.combatants) {
            if (-not $e.hostile) { continue }
            if ($e.name -match 'Barricade') { continue }
            $pos = Parse-Pos $e.position
            if ($pos) { [void]$avoid.Add($pos) }
        }
    } catch { }

    $best = $null; $bestScore = -1e9
    foreach ($c in $wg.cells) {
        $sx = [double]$c.x; $sy = [double]$c.y
        if ($sy -lt 58 -and $sx -gt 470 -and $sx -lt 900) { continue }
        if ($sx -lt 100 -and $sy -gt 310) { continue }
        if ($sx -gt 940 -and $sy -gt 595) { continue }
        if ($sx -gt 1325 -and $sy -gt 420) { continue }
        if ($useGreen -and -not $green.ContainsKey("$($c.x),$($c.y)")) { continue }
        $dScreen = [math]::Sqrt(($sx - 683) * ($sx - 683) + ($sy - 384) * ($sy - 384))
        if ($dScreen -lt $MinClickDist -or $dScreen -gt $MaxClickDist) { continue }
        $wp = Parse-Pos $c.p
        if (-not $wp) { continue }
        $blockedByAvoid = $false
        foreach ($a in $avoid) {
            $adx = $wp.X - $a.X; $adz = $wp.Z - $a.Z
            if (($adx * $adx + $adz * $adz) -lt (3.6 * 3.6)) { $blockedByAvoid = $true; break }
        }
        if ($blockedByAvoid) { continue }
        $isFailed = $false
        foreach ($f in $failed) {
            $fdx = $wp.X - $f.X; $fdz = $wp.Z - $f.Z
            if (($fdx * $fdx + $fdz * $fdz) -lt (2.5 * 2.5)) { $isFailed = $true; break }
        }
        if ($isFailed) { continue }
        $vx = $wp.X - $pp.X; $vz = $wp.Z - $pp.Z
        $along = $vx * $ux + $vz * $uz
        if ($along -lt 0.8) { continue }
        $perp = [math]::Abs($vx * (-$uz) + $vz * $ux)
        $score = $along - 0.7 * $perp
        if ($score -gt $bestScore) { $bestScore = $score; $best = $c }
    }
    if (-not $best) {
        Write-Host "No safe walkable candidate toward target in view."
        return
    }
    $wp = Parse-Pos $best.p
    $tag = if ($useGreen) { 'green' } else { 'bridge' }
    Write-Host ("    click ({0},{1}) [{2}] -> world ({3:0.0},{4:0.0}) score={5:0.0}" -f $best.x, $best.y, $tag, $wp.X, $wp.Z, $bestScore)
    if ($NoClick) { return }
    [void](Focus-GBWindow -Process 'Tyranny')
    Start-Sleep -Milliseconds 250
    Invoke-GBClick -X ([int]$best.x) -Y ([int]$best.y) -Button left
    Start-Sleep -Milliseconds $WaitMs
    $st2 = Invoke-GBBridge -Command 'state'
    $pp2 = Parse-Pos $st2.playerPosition
    $moved = [math]::Sqrt(($pp2.X - $pp.X) * ($pp2.X - $pp.X) + ($pp2.Z - $pp.Z) * ($pp2.Z - $pp.Z))
    if ($moved -lt 0.4) {
        Write-Host "    no movement - marking world point as blocked"
        [void]$failed.Add($wp)
    }
    if ($st2.inCombat) { Write-Host "Combat started after click $click."; return }
}
