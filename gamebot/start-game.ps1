#requires -Version 5.1
<#
.SYNOPSIS
    Starts Tyranny (if needed), waits for the BepInEx bridge, then loads the
    newest save ("Continue") unless -NoLoad is given.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\start-game.ps1
    powershell -ExecutionPolicy Bypass -File .\start-game.ps1 -LoadSave "Sizuka 3fe9c639975a4b53ac9399cad0e1035b .savegame"
#>
param(
    [string]$GameDir = 'C:\Users\kawai\AppData\Local\Programs\Steam\steamapps\common\Tyranny',
    [string]$LoadSave = '',
    [switch]$NoLoad,
    [switch]$NoLaunch,
    [int]$MenuTimeoutSec = 120
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'GameBot.psm1') -Force -DisableNameChecking

$proc = Get-Process Tyranny -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc -and -not $NoLaunch) {
    Write-Host "Launching Tyranny..."
    Start-Process -FilePath (Join-Path $GameDir 'Tyranny.exe') -WorkingDirectory $GameDir
} elseif ($proc) {
    Write-Host "Tyranny already running (pid $($proc.Id))."
} else {
    throw "Tyranny is not running."
}

$bridgeDir = Get-GBBridgeDir -GameDir $GameDir
$ready = Join-Path $bridgeDir 'ready.txt'
$sw = [System.Diagnostics.Stopwatch]::StartNew()
while ($sw.Elapsed.TotalSeconds -lt 90) {
    if (Test-Path $ready) {
        try {
            $st = Invoke-GBBridge -Command 'state' -TimeoutMs 3000 -BridgeDir $bridgeDir
            if ($st.ok) { break }
        } catch { }
    }
    Start-Sleep -Milliseconds 1000
}
if ($sw.Elapsed.TotalSeconds -ge 90) { throw "Bridge did not become ready within 90 s." }
Write-Host "Bridge ready after $([math]::Round($sw.Elapsed.TotalSeconds,1)) s."

# Wait for the main menu (or an already loaded game).
$sw.Restart()
$st = $null
while ($sw.Elapsed.TotalSeconds -lt $MenuTimeoutSec) {
    try { $st = Invoke-GBBridge -Command 'state' -TimeoutMs 5000 -BridgeDir $bridgeDir } catch { Start-Sleep -Seconds 1; continue }
    if ($st.menuActive -or $st.hasPlayer) { break }
    Start-Sleep -Seconds 1
}
if ($st.menuActive) { Write-Host "Main menu active after $([math]::Round($sw.Elapsed.TotalSeconds,1)) s." }
if ($NoLoad) { return }

if ($st.hasPlayer -and -not $st.menuActive) {
    Write-Host "Already in game: scene=$($st.scene) player=$($st.playerName) L$($st.playerLevel)"
    return
}

# Load the save (retry: the first LoadLastGame call right after menu start can be ignored).
$attempt = 0
while ($attempt -lt 4) {
    $attempt++
    if ($LoadSave) {
        $res = Invoke-GBBridge -Command ('load_save "' + $LoadSave + '"') -TimeoutMs 10000 -BridgeDir $bridgeDir
    } else {
        $res = Invoke-GBBridge -Command 'load_last' -TimeoutMs 10000 -BridgeDir $bridgeDir
    }
    Write-Host "Load attempt $attempt : $($res.ok)"
    Start-Sleep -Seconds 25
    $st = Invoke-GBBridge -Command 'state' -TimeoutMs 10000 -BridgeDir $bridgeDir
    if ($st.hasPlayer -and -not $st.menuActive) {
        Write-Host "Loaded: scene=$($st.scene) player=$($st.playerName) L$($st.playerLevel) map=$($st.currentMap)"
        return
    }
    Start-Sleep -Seconds 12
}
throw "Could not load a save after $attempt attempts."
