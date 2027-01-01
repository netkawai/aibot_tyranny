#requires -Version 5.1
<#
    SaveEditor — Tyranny save inspector/editor (PowerShell 5.1 + .NET only).

    Tyranny .savegame = ZIP containing:
      - saveinfo.xml       (SaveGameInfo metadata)
      - MobileObjects.save (XML text, SharpSerializer ObjectPersistencePacket[])
      - globals.dat, area .lvl/.fog, portraits, screenshot

    This module reads saveinfo + MobileObjects.save, and creates NEW edited saves
    (never overwrites the source):
      - Difficulty -> chosen difficulty in GameState and saveinfo.xml
      - Experience -> at least the target level's threshold (F(x)=50x^2+150x-200)
        for every CharacterStats below it, so the game offers/processes level-ups
      - UserSaveName + RealTimestamp updated
    AchievementTracker.m_disableAchievements is never touched (stays False).
#>

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Get-TyrannySaveFolder {
    param([string]$Path)
    if ($Path) { return $Path }
    Join-Path ([Environment]::GetFolderPath('UserProfile')) 'Saved Games\Tyranny'
}

function Read-TyrannyZipEntryBytes {
    param([System.IO.Compression.ZipArchive]$Zip, [string]$Name)
    $entry = $Zip.GetEntry($Name)
    if (-not $entry) { return $null }
    $ms = New-Object System.IO.MemoryStream
    $s = $entry.Open()
    try { $s.CopyTo($ms) } finally { $s.Close() }
    return $ms.ToArray()
}

function Get-TyrannySaveInfo {
    param([Parameter(Mandatory)][string]$Path)
    $full = (Resolve-Path -LiteralPath $Path).Path
    $zip = [System.IO.Compression.ZipFile]::OpenRead($full)
    try { $bytes = Read-TyrannyZipEntryBytes -Zip $zip -Name 'saveinfo.xml' } finally { $zip.Dispose() }
    if (-not $bytes) { throw "saveinfo.xml not found in $full" }
    $raw = [System.Text.Encoding]::UTF8.GetString($bytes).TrimStart([char]0xFEFF)
    [xml]$x = $raw
    $p = @{}
    foreach ($s in $x.Complex.Properties.Simple) { $p[$s.name] = $s.value }
    [pscustomobject]@{
        Path           = $full
        FileName       = Split-Path -Leaf $full
        PlayerName     = $p['PlayerName']
        SceneTitle     = $p['SceneTitle']
        MapName        = $p['MapName']
        Chapter        = if ($p['Chapter']) { [int]$p['Chapter'] } else { 0 }
        Difficulty     = $p['Difficulty']
        PlaytimeHours  = if ($p['PlaytimeSeconds']) { [math]::Round(([double]$p['PlaytimeSeconds']) / 3600, 1) } else { 0 }
        RealTimestamp  = $p['RealTimestamp']
        GameComplete   = $p['GameComplete']
        UserSaveName   = $p['UserSaveName']
        SaveVersion    = $p['SaveVersion']
        SessionID      = $p['SessionID']
        NewGamePlus    = $p['NewGamePlusIteration']
        SavedPackage   = $p['SavedPackage']
    }
}

function Get-TyrannySaveState {
    <# Parses MobileObjects.save XML: GameState difficulty, AchievementTracker flag, CharacterStats. #>
    param([Parameter(Mandatory)][string]$Path)
    $full = (Resolve-Path -LiteralPath $Path).Path
    $zip = [System.IO.Compression.ZipFile]::OpenRead($full)
    try { $bytes = Read-TyrannyZipEntryBytes -Zip $zip -Name 'MobileObjects.save' } finally { $zip.Dispose() }
    if (-not $bytes) { throw "MobileObjects.save not found in $full" }
    $text = [System.Text.Encoding]::UTF8.GetString($bytes).TrimStart([char]0xFEFF)
    [xml]$x = $text

    $difficulty = ''
    $achDisabled = $false
    $chars = New-Object System.Collections.ArrayList
    $gameComplete = $false

    $packets = $x.DocumentElement.SelectSingleNode('Items')
    if (-not $packets) { throw "Unexpected MobileObjects.save layout in $full" }
    foreach ($packet in $packets.ChildNodes) {
        $props = $packet.SelectSingleNode('Properties')
        if (-not $props) { continue }
        $objNameNode = $props.SelectNodes('Simple') | Where-Object { $_.name -eq 'ObjectName' } | Select-Object -First 1
        $objName = if ($objNameNode) { [string]$objNameNode.value } else { '' }

        $compNodes = $props.SelectNodes(".//SingleArray[@name='ComponentPackets']/Items/Complex")
        $varsByType = @{}
        foreach ($comp in $compNodes) {
            $tsNode = $comp.SelectSingleNode(".//Simple[@name='TypeString']")
            if (-not $tsNode) { continue }
            $type = ([string]$tsNode.value -split ',')[0].Trim()
            $dict = $comp.SelectSingleNode("./Properties/Dictionary[@name='Variables']")
            if (-not $dict) { continue }
            $h = @{}
            foreach ($it in $dict.SelectNodes("./Items/Item")) {
                $sns = $it.SelectNodes('./Simple')
                if ($sns.Count -ge 2 -and $sns[0].value) {
                    $h[[string]$sns[0].value] = [string]$sns[1].value
                }
            }
            $varsByType[$type] = $h
        }

        if ($varsByType.ContainsKey('Game.GameState')) {
            $gs = $varsByType['Game.GameState']
            if ($gs.ContainsKey('Difficulty')) { $difficulty = $gs['Difficulty'] }
            if ($gs.ContainsKey('GameComplete')) { $gameComplete = ($gs['GameComplete'] -eq 'True') }
        }
        if ($varsByType.ContainsKey('AchievementTracker')) {
            $at = $varsByType['AchievementTracker']
            if ($at.ContainsKey('m_disableAchievements')) { $achDisabled = ($at['m_disableAchievements'] -eq 'True') }
        }
        if ($varsByType.ContainsKey('Game.CharacterStats')) {
            $cs = $varsByType['Game.CharacterStats']
            $name = if ($cs.ContainsKey('OverrideName') -and $cs['OverrideName']) { $cs['OverrideName'] } else { $objName }
            $hp = ''
            if ($varsByType.ContainsKey('Game.Health')) { $hp = $varsByType['Game.Health']['CurrentHealth'] }
            $comp = ''
            if ($varsByType.ContainsKey('Game.CompanionInstanceID')) { $comp = $varsByType['Game.CompanionInstanceID']['UniqueID'] }
            [void]$chars.Add([pscustomobject]@{
                Name       = $name
                ObjectName = $objName
                Level      = if ($cs.ContainsKey('Level')) { [int]$cs['Level'] } else { 0 }
                Experience = if ($cs.ContainsKey('Experience')) { [int]$cs['Experience'] } else { 0 }
                Might      = if ($cs.ContainsKey('BaseMight')) { [int]$cs['BaseMight'] } else { 0 }
                Finesse    = if ($cs.ContainsKey('BaseFinesse')) { [int]$cs['BaseFinesse'] } else { 0 }
                Quickness  = if ($cs.ContainsKey('BaseQuickness')) { [int]$cs['BaseQuickness'] } else { 0 }
                Wits       = if ($cs.ContainsKey('BaseWits')) { [int]$cs['BaseWits'] } else { 0 }
                Resolve    = if ($cs.ContainsKey('BaseResolve')) { [int]$cs['BaseResolve'] } else { 0 }
                Vitality   = if ($cs.ContainsKey('BaseVitality')) { [int]$cs['BaseVitality'] } else { 0 }
                Health     = $hp
                CompanionGuid = $comp
            })
        }
    }

    [pscustomobject]@{
        Path                = $full
        Difficulty          = $difficulty
        AchievementsEnabled = (-not $achDisabled)
        AchievementsDisabled = $achDisabled
        GameComplete        = $gameComplete
        Characters          = @($chars | Sort-Object Level -Descending)
    }
}

function Get-TyrannySaves {
    param([string]$Folder)
    $dir = Get-TyrannySaveFolder -Path $Folder
    if (-not (Test-Path -LiteralPath $dir)) { return @() }
    $files = Get-ChildItem -LiteralPath $dir -Filter '*.savegame' -File | Sort-Object LastWriteTime -Descending
    foreach ($f in $files) {
        try {
            $info = Get-TyrannySaveInfo -Path $f.FullName
            $state = Get-TyrannySaveState -Path $f.FullName
            $chars = @($state.Characters)
            [pscustomobject]@{
                FileName      = $f.Name
                Modified      = $f.LastWriteTime
                Scene         = $info.SceneTitle
                Chapter       = $info.Chapter
                Difficulty    = $state.Difficulty
                SaveName      = $info.UserSaveName
                PlaytimeHours = $info.PlaytimeHours
                MinLevel      = ($chars | Measure-Object Level -Minimum).Minimum
                MaxLevel      = ($chars | Measure-Object Level -Maximum).Maximum
                Characters    = $chars.Count
                AchEnabled    = $state.AchievementsEnabled
                GameComplete  = $info.GameComplete
            }
        } catch {
            Write-Warning "Could not read $($f.Name): $($_.Exception.Message)"
        }
    }
}

function Backup-TyrannySaves {
    param([string]$Folder, [string]$BackupRoot)
    $dir = Get-TyrannySaveFolder -Path $Folder
    if (-not (Test-Path -LiteralPath $dir)) { throw "Save folder not found: $dir" }
    $stamp = Get-Date -Format 'yyyy-MM-dd-HHmmss'
    if (-not $BackupRoot) { $BackupRoot = Join-Path (Split-Path -Parent $dir) ("Tyranny backup " + $stamp) }
    if (Test-Path -LiteralPath $BackupRoot) { throw "Backup destination already exists: $BackupRoot" }
    New-Item -ItemType Directory -Force -Path $BackupRoot | Out-Null
    Get-ChildItem -LiteralPath $dir -Force | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $BackupRoot $_.Name) -Recurse -Force
    }
    return (Resolve-Path -LiteralPath $BackupRoot).Path
}

function Get-TyrannyExperienceForLevel {
    param([int]$Level)
    # Tyranny total XP for level X: F(x) = 50x^2 + 150x - 200
    if ($Level -lt 2) { return 0 }
    return 50 * $Level * $Level + 150 * $Level - 200
}

function New-TyrannyEditedSave {
    <#
    .SYNOPSIS
        Creates a NEW .savegame next to the source (source untouched):
        difficulty, every character's Experience raised to at least the target
        level threshold (default level 21 = 25,000 XP), save display name and
        timestamp. Achievements flag is left alone (must stay enabled).
    #>
    param(
        [Parameter(Mandatory)][string]$Source,
        [string]$OutFolder,
        [ValidateSet('Easy', 'Normal', 'Hard', 'PathOfTheDamned')][string]$Difficulty = 'Easy',
        [int]$MaxLevel = 21,
        [string]$Name = 'MaxLevel Easy'
    )
    $src = (Resolve-Path -LiteralPath $Source).Path
    if (-not $OutFolder) { $OutFolder = Split-Path -Parent $src }
    if (-not (Test-Path -LiteralPath $OutFolder)) { New-Item -ItemType Directory -Force -Path $OutFolder | Out-Null }
    $outDir = (Resolve-Path -LiteralPath $OutFolder).Path

    $zipIn = [System.IO.Compression.ZipFile]::OpenRead($src)
    try {
        $moBytes = Read-TyrannyZipEntryBytes -Zip $zipIn -Name 'MobileObjects.save'
        $siBytes = Read-TyrannyZipEntryBytes -Zip $zipIn -Name 'saveinfo.xml'
        $entryNames = @($zipIn.Entries | ForEach-Object { $_.FullName })
    } finally { $zipIn.Dispose() }
    if (-not $moBytes) { throw 'MobileObjects.save not found in source save.' }
    if (-not $siBytes) { throw 'saveinfo.xml not found in source save.' }

    $moText = [System.Text.Encoding]::UTF8.GetString($moBytes).TrimStart([char]0xFEFF)
    $state = Get-TyrannySaveState -Path $src
    if (-not $state.Characters -or $state.Characters.Count -eq 0) { throw 'No CharacterStats found in save; refusing to edit.' }

    $xpTarget = Get-TyrannyExperienceForLevel -Level $MaxLevel

    # --- patch Difficulty in GameState (string value) ---
    $gsIdx = $moText.IndexOf('value="Game.GameState, Assembly-CSharp')
    if ($gsIdx -lt 0) { throw 'Game.GameState component not found in MobileObjects.save.' }
    $diffIdx = $moText.IndexOf('<Simple value="Difficulty" />', $gsIdx)
    if ($diffIdx -lt 0) { throw 'GameState.Difficulty variable not found.' }
    $diffValIdx = $moText.IndexOf('value="', $diffIdx + 30)
    if ($diffValIdx -lt 0) { throw 'GameState.Difficulty value not found.' }
    $diffValStart = $diffValIdx + 7
    $diffValEnd = $moText.IndexOf('"', $diffValStart)
    $oldDiff = $moText.Substring($diffValStart, $diffValEnd - $diffValStart)
    $moText = $moText.Substring(0, $diffValStart) + $Difficulty + $moText.Substring($diffValEnd)

    # --- patch every CharacterStats Experience (leave Level alone) ---
    $changed = 0
    $rx = [regex]'value="Game\.CharacterStats, Assembly-CSharp'
    $matches = $rx.Matches($moText)
    for ($i = $matches.Count - 1; $i -ge 0; $i--) {
        $csIdx = $matches[$i].Index
        $xpIdx = $moText.IndexOf('<Simple value="Experience" />', $csIdx)
        if ($xpIdx -lt 0) { continue }
        # next Simple element's value attribute
        $valIdx = $moText.IndexOf('value="', $xpIdx + 30)
        if ($valIdx -lt 0) { continue }
        $valStart = $valIdx + 7
        $valEnd = $moText.IndexOf('"', $valStart)
        if ($valEnd -lt 0) { continue }
        $oldXp = 0
        [void][int]::TryParse($moText.Substring($valStart, $valEnd - $valStart), [ref]$oldXp)
        if ($oldXp -lt $xpTarget) {
            $moText = $moText.Substring(0, $valStart) + $xpTarget + $moText.Substring($valEnd)
            $changed++
        }
    }
    if ($changed -eq 0) { Write-Warning "No character Experience was below target XP $xpTarget (level $MaxLevel)." }

    # --- patch saveinfo.xml ---
    $xmlText = [System.Text.Encoding]::UTF8.GetString($siBytes).TrimStart([char]0xFEFF)
    $xmlText = [regex]::Replace($xmlText, '(<Simple\s+name="Difficulty"[^>]*?value=")[^"]*(")', ('${1}' + $Difficulty + '${2}'))
    $xmlText = [regex]::Replace($xmlText, '(<Simple\s+name="UserSaveName"[^>]*?value=")[^"]*(")', ('${1}' + [System.Security.SecurityElement]::Escape($Name) + '${2}'))
    $stamp = (Get-Date).ToString('MM/dd/yyyy HH:mm:ss', [System.Globalization.CultureInfo]::InvariantCulture)
    $xmlText = [regex]::Replace($xmlText, '(<Simple\s+name="RealTimestamp"[^>]*?value=")[^"]*(")', ('${1}' + $stamp + '${2}'))

    $info = Get-TyrannySaveInfo -Path $src
    $player = if ($info.PlayerName) { $info.PlayerName } else { 'Tyranny' }
    $guid = ([guid]::NewGuid()).ToString('N')
    $destName = "$player $guid .savegame"
    $dest = Join-Path $outDir $destName
    while (Test-Path -LiteralPath $dest) { $guid = ([guid]::NewGuid()).ToString('N'); $destName = "$player $guid .savegame"; $dest = Join-Path $outDir $destName }

    # --- write new zip (same entry order, patched entries replaced) ---
    $zipIn = [System.IO.Compression.ZipFile]::OpenRead($src)
    $zipOut = [System.IO.Compression.ZipFile]::Open($dest, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($entryName in $entryNames) {
            $e = $zipIn.GetEntry($entryName)
            $ne = $zipOut.CreateEntry($entryName, [System.IO.Compression.CompressionLevel]::Optimal)
            $os = $ne.Open()
            try {
                if ($entryName -eq 'MobileObjects.save') {
                    $b = (New-Object System.Text.UTF8Encoding($false)).GetBytes($moText)
                    $os.Write($b, 0, $b.Length)
                } elseif ($entryName -eq 'saveinfo.xml') {
                    $b = (New-Object System.Text.UTF8Encoding($false)).GetBytes($xmlText)
                    $os.Write($b, 0, $b.Length)
                } else {
                    $is = $e.Open()
                    try { $is.CopyTo($os) } finally { $is.Close() }
                }
            } finally { $os.Close() }
        }
    } finally {
        $zipOut.Dispose()
        $zipIn.Dispose()
    }

    $newInfo = Get-TyrannySaveInfo -Path $dest
    $newState = Get-TyrannySaveState -Path $dest
    [pscustomobject]@{
        Path                = $dest
        Source              = $src
        Difficulty          = $newState.Difficulty
        SaveInfoDifficulty  = $newInfo.Difficulty
        SaveName            = $newInfo.UserSaveName
        MaxLevel            = $MaxLevel
        TargetXP            = $xpTarget
        CharactersEdited    = $changed
        AchievementsEnabled = $newState.AchievementsEnabled
        Characters          = $newState.Characters
    }
}

Export-ModuleMember -Function *-Tyranny*
