#requires -Version 5.1
<#
.SYNOPSIS
    Start/stop a game recording for Tyranny (video frames from the in-game
    bridge + game audio from Stereo Mix) and assemble a QuickTime-compatible MP4.

.DESCRIPTION
    Video frames are captured inside the game process via the bridge command
    `rec_start <dir> <fps> <quality>` (end-of-frame ReadPixels + JPEG), which
    works reliably for Tyranny's fullscreen D3D9 renderer. Audio is captured
    in parallel with ffmpeg dshow (Stereo Mix) by a hidden worker. On Stop the
    frames + audio are muxed with ffmpeg (H.264 Main yuv420p + AAC-LC stereo
    48 kHz + faststart).

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\record-video.ps1 -Action Start -Name "graven-ashe"
    # ... play the battle ...
    powershell -ExecutionPolicy Bypass -File .\record-video.ps1 -Action Stop
#>
param(
    [ValidateSet('Start', 'Stop', 'Status', 'AudioWorker')]
    [string]$Action = 'Start',
    [string]$Name = 'battle',
    [int]$Fps = 10,
    [int]$Quality = 82,
    [string]$AudioDevice = 'Stereo Mix (Realtek(R) Audio)',
    [switch]$NoAudio,
    [switch]$NoMux,
    [string]$OutputDir,
    [string]$Output,
    [string]$StopFlag,
    [string]$AudioOut,
    [string]$Log
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'GameBot.psm1') -Force -DisableNameChecking

function Get-FfmpegPath {
    $cmd = Get-Command ffmpeg.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $known = 'C:\Users\kawai\AppData\Local\Microsoft\WinGet\Packages\Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe\ffmpeg-9.1-full_build\bin\ffmpeg.exe'
    if (Test-Path $known) { return $known }
    throw 'ffmpeg.exe not found (install with: winget install --id Gyan.FFmpeg --exact)'
}

if (-not $OutputDir) { $OutputDir = Join-Path (Split-Path -Parent $PSScriptRoot) 'recordings' }

if ($Action -eq 'AudioWorker') {
    $ff = Get-FfmpegPath
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $ff
    $psi.Arguments = ('-y -hide_banner -loglevel warning -f dshow -i "audio={0}" -af "loudnorm=I=-18:TP=-1.5:LRA=11" -c:a pcm_s16le -ar 48000 -ac 2 "{1}"' -f $AudioDevice, $AudioOut)
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardInput = $true
    $psi.RedirectStandardError = $true
    $p = New-Object System.Diagnostics.Process
    $p.StartInfo = $psi
    [void]$p.Start()
    $errTask = $p.StandardError.ReadToEndAsync()
    while (-not $p.HasExited) {
        if (Test-Path -LiteralPath $StopFlag) { break }
        Start-Sleep -Milliseconds 150
    }
    if (-not $p.HasExited) {
        try { $p.StandardInput.WriteLine('q'); $p.StandardInput.Flush() } catch { }
        if (-not $p.WaitForExit(15000)) { try { $p.Kill() } catch { } }
    }
    try { $err = $errTask.Result; if ($Log -and $err) { Set-Content -LiteralPath $Log -Value $err -Encoding UTF8 } } catch { }
    exit 0
}

if ($Action -eq 'Start') {
    New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $base = Join-Path $OutputDir ("$stamp-$Name")
    $framesDir = "$base-frames"
    $audioOut = "$base-audio.wav"
    $audioLog = "$base-audio.log"
    $audioFlag = "$base-audio-stop.flag"
    New-Item -ItemType Directory -Force -Path $framesDir | Out-Null

    $audioPid = $null
    if (-not $NoAudio) {
        $workerArgs = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-Action', 'AudioWorker', '-AudioOut', "`"$audioOut`"", '-StopFlag', "`"$audioFlag`"", '-Log', "`"$audioLog`"", '-AudioDevice', "`"$AudioDevice`"")
        $wp = Start-Process -FilePath 'powershell.exe' -ArgumentList $workerArgs -WindowStyle Hidden -PassThru
        $audioPid = $wp.Id
    }

    $res = Invoke-GBBridge -Command ("rec_start `"$framesDir`" $Fps $Quality")
    if (-not $res.ok) { throw "Bridge rec_start failed: $($res.error)" }

    $meta = [pscustomobject]@{
        Started   = (Get-Date).ToString('o')
        Fps       = $Fps
        Quality   = $Quality
        FramesDir = $framesDir
        AudioOut  = if ($NoAudio) { '' } else { $audioOut }
        AudioPid  = $audioPid
        AudioFlag = $audioFlag
        AudioLog  = $audioLog
        Base      = $base
        Output    = if ($Output) { $Output } else { "$base-quicktime.mp4" }
    }
    $metaPath = Join-Path $OutputDir 'current-recording.json'
    $meta | ConvertTo-Json | Set-Content -LiteralPath $metaPath -Encoding UTF8
    Start-Sleep -Seconds 1
    $st = Invoke-GBBridge -Command 'rec_status'
    Write-Host "Recording started: $framesDir (recording=$($st.recording), frames=$($st.frames), fps=$Fps, audio=$(-not $NoAudio))"
    return
}

if ($Action -eq 'Status') {
    $metaPath = Join-Path $OutputDir 'current-recording.json'
    if (Test-Path -LiteralPath $metaPath) { Get-Content -LiteralPath $metaPath -Raw }
    try { Invoke-GBBridge -Command 'rec_status' | ConvertTo-Json } catch { Write-Host "bridge: $($_.Exception.Message)" }
    return
}

if ($Action -eq 'Stop') {
    $metaPath = Join-Path $OutputDir 'current-recording.json'
    if (-not (Test-Path -LiteralPath $metaPath)) { throw "No active recording metadata: $metaPath" }
    $meta = Get-Content -LiteralPath $metaPath -Raw | ConvertFrom-Json
    $res = Invoke-GBBridge -Command 'rec_stop'
    $frames = [int]$res.frames
    Write-Host "Bridge recording stopped: $frames frames in $($meta.FramesDir)"
    if ($meta.AudioPid) {
        Set-Content -LiteralPath $meta.AudioFlag -Value 'stop' -Encoding ASCII
        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        while ($sw.Elapsed.TotalSeconds -lt 25) {
            $alive = Get-Process -Id $meta.AudioPid -ErrorAction SilentlyContinue
            if (-not $alive) { break }
            Start-Sleep -Milliseconds 300
        }
        Start-Sleep -Milliseconds 500
    }
    if ($NoMux) { Remove-Item -LiteralPath $metaPath -Force -ErrorAction SilentlyContinue; return }
    if ($frames -le 0) { throw "No frames were captured; cannot build video." }
    $ff = Get-FfmpegPath
    $out = $meta.Output
    $pattern = Join-Path $meta.FramesDir 'frame_%06d.jpg'
    $hasAudio = $meta.AudioOut -and (Test-Path -LiteralPath $meta.AudioOut) -and ((Get-Item -LiteralPath $meta.AudioOut).Length -gt 1000)
    $args = @('-y', '-hide_banner', '-loglevel', 'warning', '-framerate', [string]$meta.Fps, '-i', $pattern)
    if ($hasAudio) { $args += @('-i', $meta.AudioOut) }
    $args += @('-vf', 'scale=in_range=full:out_range=tv,format=yuv420p', '-color_range', 'tv', '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '23', '-profile:v', 'main', '-level:v', '4.0', '-pix_fmt', 'yuv420p', '-tag:v', 'avc1')
    if ($hasAudio) { $args += @('-af', 'apad', '-c:a', 'aac', '-profile:a', 'aac_low', '-b:a', '160k', '-ac', '2', '-ar', '48000', '-shortest') }
    $args += @('-movflags', '+faststart', $out)
    & $ff @args
    if ($LASTEXITCODE -ne 0) { throw "ffmpeg mux failed with exit code $LASTEXITCODE" }
    $size = (Get-Item -LiteralPath $out).Length
    Write-Host "Recording finished: $out ($size bytes, frames=$frames, audio=$hasAudio)"
    Remove-Item -LiteralPath $metaPath -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $meta.AudioFlag -Force -ErrorAction SilentlyContinue
    return
}
