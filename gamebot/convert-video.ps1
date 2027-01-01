#requires -Version 5.1
<#
.SYNOPSIS
    Re-encode a recording to a QuickTime-compatible MP4 (H.264 Main + AAC-LC).
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\convert-video.ps1 -InputPath ..\recordings\foo.mp4
#>
param(
    [Parameter(Mandatory)][string]$InputPath,
    [string]$OutputPath
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $InputPath)) { throw "Input not found: $InputPath" }
if (-not $OutputPath) {
    $dir = Split-Path -Parent (Resolve-Path -LiteralPath $InputPath).Path
    $base = [System.IO.Path]::GetFileNameWithoutExtension($InputPath)
    $OutputPath = Join-Path $dir ($base + '-quicktime.mp4')
}
$ff = Get-Command ffmpeg.exe -ErrorAction SilentlyContinue
if (-not $ff) {
    $known = 'C:\Users\kawai\AppData\Local\Microsoft\WinGet\Packages\Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe\ffmpeg-9.1-full_build\bin\ffmpeg.exe'
    if (Test-Path $known) { $ff = $known } else { throw 'ffmpeg.exe not found' }
} else { $ff = $ff.Source }
& $ff -y -hide_banner -loglevel warning -i $InputPath -c:v libx264 -preset veryfast -crf 23 -profile:v main -level:v 4.0 -pix_fmt yuv420p -tag:v avc1 -c:a aac -profile:a aac_low -b:a 128k -ac 2 -ar 48000 -movflags +faststart $OutputPath
if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed with exit code $LASTEXITCODE" }
Write-Host "Converted: $OutputPath ($((Get-Item -LiteralPath $OutputPath).Length) bytes)"
