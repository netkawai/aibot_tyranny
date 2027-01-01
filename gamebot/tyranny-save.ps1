#requires -Version 5.1
<#
.SYNOPSIS
    Tyranny save inspector / backup / editor CLI.

.EXAMPLE
    .\tyranny-save.ps1 list
    .\tyranny-save.ps1 inspect
    .\tyranny-save.ps1 backup
    .\tyranny-save.ps1 edit -MaxLevel 21 -Difficulty Easy -Name "MaxLevel Easy"
#>
param(
    [Parameter(Position = 0)][string]$Command = 'list',
    [Parameter(Position = 1, ValueFromRemainingArguments = $true)][string[]]$Rest,
    [string]$Path,
    [string]$Source,
    [string]$Folder,
    [ValidateSet('Easy', 'Normal', 'Hard', 'PathOfTheDamned')][string]$Difficulty = 'Easy',
    [int]$MaxLevel = 21,
    [string]$Name = 'MaxLevel Easy'
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'SaveEditor.psm1') -Force -DisableNameChecking

function Resolve-NewestSave {
    $dir = Get-TyrannySaveFolder -Path $Folder
    $f = Get-ChildItem -LiteralPath $dir -Filter '*.savegame' -File | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $f) { throw "No .savegame files in $dir" }
    return $f.FullName
}

switch ($Command.ToLowerInvariant()) {
    'list' {
        Get-TyrannySaves -Folder $Folder | Format-Table FileName, Modified, Scene, Chapter, Difficulty, MinLevel, MaxLevel, Characters, AchEnabled, SaveName -AutoSize | Out-String -Width 260 | Write-Host
    }
    'inspect' {
        $target = if ($Path) { $Path } elseif ($Rest -and $Rest.Count -ge 1) { $Rest[0] } else { Resolve-NewestSave }
        $info = Get-TyrannySaveInfo -Path $target
        $state = Get-TyrannySaveState -Path $target
        Write-Host "=== Save info ==="
        $info | Format-List PlayerName, SceneTitle, MapName, Chapter, Difficulty, PlaytimeHours, RealTimestamp, GameComplete, UserSaveName, SaveVersion, SessionID, NewGamePlus, SavedPackage, FileName | Out-String -Width 200 | Write-Host
        Write-Host "=== Game state ==="
        [pscustomobject]@{
            Difficulty           = $state.Difficulty
            AchievementsEnabled  = $state.AchievementsEnabled
            AchievementsDisabled = $state.AchievementsDisabled
            GameComplete         = $state.GameComplete
        } | Format-List | Out-String | Write-Host
        Write-Host "=== Characters ==="
        $state.Characters | Format-Table Name, ObjectName, Level, Experience, Might, Finesse, Quickness, Wits, Resolve, Vitality, Health -AutoSize | Out-String -Width 260 | Write-Host
    }
    'backup' {
        $bak = Backup-TyrannySaves -Folder $Folder
        Write-Host "Backup: $bak"
    }
    'edit' {
        $target = if ($Source) { $Source } elseif ($Path) { $Path } else { Resolve-NewestSave }
        $res = New-TyrannyEditedSave -Source $target -OutFolder $Folder -Difficulty $Difficulty -MaxLevel $MaxLevel -Name $Name
        Write-Host "New save: $($res.Path)"
        Write-Host "Difficulty=$($res.Difficulty) (saveinfo=$($res.SaveInfoDifficulty)) Name='$($res.SaveName)' TargetLevel=$($res.MaxLevel) TargetXP=$($res.TargetXP) CharactersEdited=$($res.CharactersEdited) AchievementsEnabled=$($res.AchievementsEnabled)"
        $res.Characters | Format-Table Name, ObjectName, Level, Experience -AutoSize | Out-String -Width 200 | Write-Host
    }
    default {
        Write-Host @'
Tyranny save CLI:
  tyranny-save.ps1 list
  tyranny-save.ps1 inspect [path]
  tyranny-save.ps1 backup
  tyranny-save.ps1 edit [-Source path] [-MaxLevel 21] [-Difficulty Easy|Normal|Hard|PathOfTheDamned] [-Name "MaxLevel Easy"]
'@
    }
}
