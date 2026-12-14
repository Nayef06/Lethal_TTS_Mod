param(
    [string] $Text = 'Sam says, meet at the ship.',
    [string] $Voice,
    [ValidateRange(-10, 10)]
    [int] $Rate = 0,
    [switch] $ListVoices,
    [string] $OutputPath
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Speech

$speaker = [System.Speech.Synthesis.SpeechSynthesizer]::new()
try {
    if ($ListVoices) {
        $speaker.GetInstalledVoices() | Where-Object Enabled | ForEach-Object { $_.VoiceInfo.Name }
        return
    }

    if ($Voice) {
        $speaker.SelectVoice($Voice)
    }
    $speaker.Rate = $Rate

    if ($OutputPath) {
        $wavePath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
        $speaker.SetOutputToWaveFile($wavePath)
    } else {
        $speaker.SetOutputToDefaultAudioDevice()
    }

    $speaker.Speak($Text)
} finally {
    $speaker.Dispose()
}
