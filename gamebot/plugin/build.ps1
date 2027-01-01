#requires -Version 5.1
<#
.SYNOPSIS
    Builds TyrannyBotBridge.dll and installs it into the Tyranny BepInEx plugins folder.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\build.ps1
#>
param(
    [string]$GameDir = 'C:\Users\kawai\AppData\Local\Programs\Steam\steamapps\common\Tyranny',
    [switch]$NoInstall
)

$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }
$managed = Join-Path $GameDir 'Data\Managed'
$bepCore = Join-Path $GameDir 'BepInEx\core'
if (-not (Test-Path (Join-Path $bepCore 'BepInEx.dll'))) { throw "BepInEx is not installed in $GameDir (missing BepInEx\core\BepInEx.dll)" }

$src = Join-Path $PSScriptRoot 'TyrannyBotBridge.cs'
$outDir = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$dll = Join-Path $outDir 'TyrannyBotBridge.dll'

$refs = @(
    (Join-Path $bepCore 'BepInEx.dll'),
    (Join-Path $bepCore '0Harmony.dll'),
    (Join-Path $managed 'UnityEngine.dll'),
    (Join-Path $managed 'Assembly-CSharp.dll'),
    (Join-Path $managed 'Assembly-CSharp-firstpass.dll'),
    (Join-Path $managed 'OEIFormats.dll')
)
$args = @('/nologo', '/target:library', '/optimize+', '/debug-', "/out:$dll")
foreach ($r in $refs) { $args += "/r:$r" }
$args += $src

& $csc @args
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
Write-Host "Built: $dll ($((Get-Item $dll).Length) bytes)"

if (-not $NoInstall) {
    $pluginDir = Join-Path $GameDir 'BepInEx\plugins\TyrannyBotBridge'
    New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null
    Copy-Item -Path $dll -Destination (Join-Path $pluginDir 'TyrannyBotBridge.dll') -Force
    Write-Host "Installed: $(Join-Path $pluginDir 'TyrannyBotBridge.dll')"
}
