#requires -Version 5.1
<#
.SYNOPSIS
    Screenshot passability analyzer for Tyranny / Pillars of Eternity.

.DESCRIPTION
    Classifies screenshot cells into walkable / blocked / unknown using the
    graphical patterns learned from Pillars of Eternity scenes, optionally
    compares against the Tyranny bridge's navmesh ground truth (`walkgrid`),
    and writes an annotated overlay PNG with candidate click targets.

.EXAMPLE
    # Tyranny live screenshot + bridge ground truth
    .\passability.ps1 -Image ..\scenes\01-scarlet-chorus-camp.png -Bridge -Out .\passability\out\camp-overlay.png

    # PoE screenshot (image patterns only)
    .\passability.ps1 -Image C:\Users\kawai\repos\aibot_pillars_of_eternity\scenes\125-tower1-start.png -Game poe -Out .\passability\out\poe-tower1.png
#>
param(
    [Parameter(Mandatory)][string]$Image,
    [string]$Out,
    [ValidateSet('tyranny', 'poe')][string]$Game = 'tyranny',
    [int]$Step = 24,
    [switch]$Bridge,
    [int]$BridgeStep = 24,
    [int]$PartyX = 683,
    [int]$PartyY = 384,
    [switch]$Json
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'GameBot.psm1') -Force -DisableNameChecking
Import-Module (Join-Path $PSScriptRoot 'Passability.psm1') -Force -DisableNameChecking

if (-not $Out) {
    $base = [System.IO.Path]::GetFileNameWithoutExtension($Image)
    $Out = Join-Path (Join-Path $PSScriptRoot 'passability\out') ("$base-overlay.png")
}
$params = @{
    Image = $Image; Out = $Out; Game = $Game; Step = $Step
    PartyX = $PartyX; PartyY = $PartyY; BridgeStep = $BridgeStep
}
if ($Bridge) { $params.UseBridge = $true }
$r = Invoke-PassabilityAnalysis @params
if ($Json) { $r | ConvertTo-Json -Depth 4 } else { $r | Format-List }
