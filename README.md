# Discord Game Detector

[Русская версия: README.ru.md](README.ru.md)

A Windows utility that launches "fake" game processes so Discord shows **"Playing …" (Game Activity)** status in your profile without actually installing the games.

## What is this

Sometimes you want Discord to display a game status, but you don't want to install the game itself or it's unavailable. The program copies its own executable under the target process name and runs it — Discord sees the process and pulls the status and icon from its detectable-games list.

## Features

- Loads the detectable-games list from the Discord API (`https://discord.com/api/applications/detectable`) and caches it in `detectable.json`.
- Finds a game by name and launches the process with the `--fakegame` argument.
- Fake-process window sized 160×90 in the corner of the screen — Discord requires a visible window for detection.
- Run / Stop buttons for games from the list, manual process name input (Manual Mode), and a staged run log [1/4]…[4/4].
- Support for all Minecraft versions (Java Edition, Bedrock, Dungeons, Legends, Story Mode, Preview, etc.) with correct executable names from the Discord list.
- Steam games: copies the process into `steamapps/common/<game>/` and creates `appmanifest_<appid>.acf`.

## Languages and themes

- **Language:** Russian / English. Automatically detected from the Windows system language; the choice is saved in `settings.json`.
- **Theme:** Auto / Light / Dark. In Auto mode it follows the Windows appearance; the choice is saved in `settings.json`.

## Usage

1. Install **.NET 8 Desktop Runtime** (if not already installed): https://dotnet.microsoft.com/download/dotnet/8.0
2. Run `DiscordGameDetector.exe`.
3. Find a game via search or enter a process name manually in Manual Mode.
4. Press **Run**. To stop — press **Stop**.
5. Discord will show the game status with its icon.

## Manual Mode

Manual Mode lets you run any process name that isn't in the detectable list. Just type the executable name (e.g. `minecraft.windows.exe`) and press Run — the program will copy itself under that name and launch it.

## Data location

All program files live in `%LOCALAPPDATA%\DiscordGameDetector` (by default `C:\Users\<name>\AppData\Local\DiscordGameDetector`):

- `DiscordGameDetector.exe` — the program itself
- `detectable.json` — cached Discord game list
- `games\` — copies of launched processes
- `settings.json` — language and theme selection
- `icon.ico` — program icon

A desktop shortcut is optional; its `WorkingDirectory` must point to the program folder.

## ⚠️ Discord ToS warning

The program **does not patch or inject into Discord** — it only launches separate processes with game names. Usage may violate Discord's Terms of Service (ToS) and result in an account ban. You use this program at your own risk. The author is not responsible for bans.

## Build

Requires .NET 8 SDK.

```bash
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

The finished `DiscordGameDetector.exe` will be in `bin\Release\net8.0-windows\win-x64\publish\`.

## License

MIT License

Copyright (c) 2026 cropsyy
