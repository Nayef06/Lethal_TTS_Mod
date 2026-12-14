# NoMicAccessebility

A client-side chat accessibility mod for Lethal Company. It plays a ping or reads a message aloud when another player's text chat appears in your HUD. The game's chat range and walkie-talkie rules still apply.

## Install

Install the package in a Lethal Company profile with BepInEx 5. NoMicAccessebility was tested with Lethal Company v81. For a ZIP downloaded from GitHub Releases, use **Settings → Profile → Import local mod** in Thunderstore Mod Manager. Launch the profile with **Modded**.

## Use

Open **Settings → Accessibility → Chat audio**, choose a mode, and select **Confirm changes**. Your choice is saved locally.

- **TTS** reads the message text with Microsoft David Desktop at rate 2. This uses Windows speech synthesis and plays through your default Windows audio device.
- **Ping** plays a short notification sound. This is the default for a fresh install.
- **Off** silences chat audio.

Host a session and open the pause menu to use **Send TTS test message**. The server posts a test line in chat. Each player running the mod hears the test in their selected mode.

## Build from source

Use the .NET 8 SDK, a local Lethal Company installation, and a BepInEx 5 installation. The project looks for the game in the default Steam library on Windows. If the game is in another library, pass `-p:GameManagedDir="<path to Lethal Company_Data/Managed>"`.

For a mod manager profile, set `BepInExCoreDir` to that profile's `BepInEx/core` folder. For a manual BepInEx installation in the game directory, `dotnet build -c Release` can use that installation directly.

```powershell
$profile = 'C:\path\to\your\LethalCompany\profile'
dotnet build -c Release "-p:BepInExCoreDir=$profile\BepInEx\core"
.\Pack.ps1
```

`Pack.ps1` writes a Thunderstore ZIP to `bin/`. Use that ZIP as the GitHub release asset and as the Thunderstore upload. For a new version, update `manifest.json`, `NoMicAccessebility.csproj`, and the BepInEx version in `Plugin.cs` before rebuilding.
