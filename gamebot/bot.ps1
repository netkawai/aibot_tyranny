#requires -Version 5.1
<#
.SYNOPSIS
    GameBot CLI - drive Tyranny from the command line.

.EXAMPLES
    .\bot.ps1 windows
    .\bot.ps1 focus PillarsOfEternity
    .\bot.ps1 screenshot shots\game.png PillarsOfEternity
    .\bot.ps1 key "~"
    .\bot.ps1 console "Difficulty 1"
    .\bot.ps1 run scripts\yenwood-console.json
#>
param(
    [Parameter(Position = 0)][string]$Command = 'help',
    [Parameter(Position = 1, ValueFromRemainingArguments = $true)][string[]]$Rest
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'GameBot.psm1') -Force -DisableNameChecking

function Show-Usage {
    @'
GameBot CLI (Tyranny)

  bot.ps1 windows                               list visible windows
  bot.ps1 focus <process>                       bring a window to the foreground
  bot.ps1 screenshot [path] [process]           capture full screen or a window
  bot.ps1 key <combo>                           send key/combo (enter, ~, ctrl+a, ...)
  bot.ps1 type <text...>                        type text
  bot.ps1 click <x> <y> [left|right|middle]     click at screen coordinates
  bot.ps1 scroll <amount>                       mouse wheel (120 = one notch)
  bot.ps1 console <command...>                  toggle console, run one command
  bot.ps1 run <script.json>                     run a JSON bot script
  bot.ps1 bridge <command...>                   send a command to the in-game TyrannyBotBridge plugin
  bot.ps1 state                                 show live game state from TyrannyBotBridge

Safety: hold Ctrl+Alt+Q or create stop.flag in this folder to abort a running script.
'@
}

switch ($Command.ToLowerInvariant()) {
    'help' { Show-Usage }
    'windows' {
        Get-GBWindow | Sort-Object ProcessName, Title | Format-Table ProcessName, ProcessId, Title, X, Y, Width, Height, Handle -AutoSize | Out-String -Width 240 | Write-Host
    }
    'focus' {
        if (-not $Rest -or $Rest.Count -lt 1) { throw 'usage: bot.ps1 focus <process>' }
        Focus-GBWindow -Process $Rest[0] | Format-List ProcessName, ProcessId, Title, X, Y, Width, Height, Handle
    }
    'screenshot' {
        $p = if ($Rest.Count -ge 1) { $Rest[0] } else { $null }
        $proc = if ($Rest.Count -ge 2) { $Rest[1] } else { $null }
        $f = Save-GBScreenshot -Path $p -Process $proc
        Write-Host "screenshot: $f"
    }
    'key' {
        if (-not $Rest -or $Rest.Count -lt 1) { throw 'usage: bot.ps1 key <combo>' }
        Send-GBKey -Keys $Rest[0]
    }
    'type' {
        if (-not $Rest -or $Rest.Count -lt 1) { throw 'usage: bot.ps1 type <text>' }
        Send-GBText -Text ($Rest -join ' ')
    }
    'click' {
        if (-not $Rest -or $Rest.Count -lt 2) { throw 'usage: bot.ps1 click <x> <y> [button]' }
        $btn = if ($Rest.Count -ge 3) { $Rest[2] } else { 'left' }
        Invoke-GBClick -X ([int]$Rest[0]) -Y ([int]$Rest[1]) -Button $btn
    }
    'scroll' {
        if (-not $Rest -or $Rest.Count -lt 1) { throw 'usage: bot.ps1 scroll <amount>' }
        Send-GBScroll -Amount ([int]$Rest[0])
    }
    'console' {
        if (-not $Rest -or $Rest.Count -lt 1) { throw 'usage: bot.ps1 console <command>' }
        Send-GBKey -Keys '~'
        Start-Sleep -Milliseconds 350
        Invoke-GBConsoleCommand -Command ($Rest -join ' ')
        Send-GBKey -Keys '~'
    }
    'run' {
        if (-not $Rest -or $Rest.Count -lt 1) { throw 'usage: bot.ps1 run <script.json>' }
        Invoke-GBScript -Path $Rest[0]
    }
    'bridge' {
        if (-not $Rest -or $Rest.Count -lt 1) { throw 'usage: bot.ps1 bridge <command...>' }
        Invoke-GBBridge -Command ($Rest -join ' ') | ConvertTo-Json -Depth 8
    }
    'state' {
        Invoke-GBBridge -Command 'state' | ConvertTo-Json -Depth 8
    }
    default { Show-Usage }
}
