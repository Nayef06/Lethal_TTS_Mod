$ErrorActionPreference = 'Stop'

$manifestPath = Join-Path $PSScriptRoot 'manifest.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$dllPath = Join-Path $PSScriptRoot "bin/Release/netstandard2.1/$($manifest.name).dll"
if (!(Test-Path -LiteralPath $dllPath)) {
    throw 'Run dotnet build -c Release before packaging the mod.'
}
$builtVersion = [Reflection.AssemblyName]::GetAssemblyName($dllPath).Version.ToString(3)
if ($builtVersion -ne $manifest.version_number) {
    throw "The DLL version ($builtVersion) differs from the manifest version ($($manifest.version_number)). Rebuild before packaging."
}

$packageDirectory = Join-Path $PSScriptRoot 'bin/Thunderstore'
New-Item -ItemType Directory -Path $packageDirectory -Force | Out-Null
$packageIconPath = Join-Path $packageDirectory 'icon.png'

Add-Type -AssemblyName System.Drawing
$sourceIcon = [System.Drawing.Image]::FromFile((Join-Path $PSScriptRoot 'icon.png'))
try {
    $packageIcon = [System.Drawing.Bitmap]::new($sourceIcon, 256, 256)
    try {
        $packageIcon.Save($packageIconPath, [System.Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $packageIcon.Dispose()
    }
} finally {
    $sourceIcon.Dispose()
}

$readmePath = Join-Path $PSScriptRoot 'README.md'
$changelogPath = Join-Path $PSScriptRoot 'CHANGELOG.md'
$pingPath = Join-Path $PSScriptRoot 'ping.mp3'
$zipPath = Join-Path $PSScriptRoot "bin/Nayef-$($manifest.name)-$($manifest.version_number).zip"
Compress-Archive -LiteralPath $manifestPath, $readmePath, $changelogPath, $packageIconPath, $dllPath, $pingPath -DestinationPath $zipPath -Force
Write-Output $zipPath
