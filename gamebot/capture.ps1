#requires -Version 5.1
<#
.SYNOPSIS
    Captures one frame of the game/desktop via ffmpeg ddagrab (works for Tyranny's
    fullscreen D3D9 output where GDI CopyFromScreen only sees the desktop).

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\capture.ps1 -Path ..\scenes\game.png
#>
param(
    [Parameter(Mandatory)][string]$Path,
    [string]$Ffmpeg = ''
)

$ErrorActionPreference = 'Stop'
if (-not $Ffmpeg) {
    $cmd = Get-Command ffmpeg.exe -ErrorAction SilentlyContinue
    if ($cmd) { $Ffmpeg = $cmd.Source }
    else {
        $known = 'C:\Users\kawai\AppData\Local\Microsoft\WinGet\Packages\Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe\ffmpeg-9.1-full_build\bin\ffmpeg.exe'
        if (Test-Path $known) { $Ffmpeg = $known } else { throw 'ffmpeg.exe not found' }
    }
}
$full = [System.IO.Path]::GetFullPath($Path)
$dir = Split-Path -Parent $full
if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
& $Ffmpeg -y -hide_banner -loglevel error -filter_complex "ddagrab=output_idx=0:framerate=30,hwdownload,format=bgra" -frames:v 1 $full
if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed with exit code $LASTEXITCODE" }
Write-Host "Captured: $full ($((Get-Item -LiteralPath $full).Length) bytes)"
