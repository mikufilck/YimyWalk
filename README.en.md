# YimyWalk · Yimy desktop pet

[简体中文](README.md)

YimyWalk is an offline desktop pet for Windows. Let Yimy wander around your desktop and hop onto window edges. Open her scrapbook from the system tray to manage your pets and their interactions.

**[Download for Windows x64](https://github.com/mikufilck/YimyWalk/releases/latest)** · [Release notes](RELEASE_NOTES.md) · [Character guide](docs/CHARACTER_FORMAT.md)

![The YimyWalk scrapbook, with Yimy's artwork on the left and a pink ticket for choosing a character and quantity on the right](docs/assets/ui-overview.png)

## Getting started

1. Download `yimywalk-v*-win-x64.zip` and extract the whole archive. The portable package includes the runtime.
2. Launch `YimyWalk.exe`. Yimy will appear on your first run. Later launches restore your pet lineup and individual settings.
3. Click the YimyWalk icon in the Windows notification area to open the scrapbook. To quit, choose **退出 YimyWalk** (Exit YimyWalk) from the tray menu.

**Maintenance support covers version 1.0.0 and later.** The in-app labels quoted below are in Chinese.

## Interacting with Yimy

| Action | What happens |
| --- | --- |
| Left-click | Yimy says a random line. |
| Drag and release | Pick up a pet and drop it anywhere on the desktop. A quick flick tosses it. |
| Right-click | Open a menu that follows the pet. Drop food, toggle walking, open the pet's details, or remove it. Right-click again to close the menu. |
| Drop food | One serving appears at the bottom center of the desktop. A nearby pet can claim it if it isn't full. |

The scrapbook has five tabs for the desktop, pets, characters, interactions, and settings. Create several pets at once from the home tab and adjust each pet's scale, walking, and activity. Use the tray to hide pets for a while, or enable **全屏时自动收起桌宠** in Settings to hide them automatically during fullscreen use.

YimyWalk runs offline by default and requires no account or administrator privileges. It stores settings and your pet lineup in `%LocalAppData%\YimyWalk`.

## Add your own character

Place a **transparent 3×3 PNG sprite sheet** at `Characters/<role-directory>/sprite.png`. Open the Characters tab and select **刷新角色** (Refresh characters). The nine frames are three idle poses, three right-facing walk poses, takeoff, midair, and falling. Add an optional `character.json` to tune animation and movement, or `dialogue.txt` to supply dialogue. The package includes Yimy in color, Yimy in line art, and slime. [Character format and validation](docs/CHARACTER_FORMAT.md) · [Character template](examples/character-template/README.md)

## Development

`YimyWalk.Core` loads characters and runs physics, state transitions, food, and dialogue rules. `YimyWalk.App` handles Windows input, transparent rendering, the tray, and the scrapbook. One host manages all pets. Each pet has its own state and transparent window, and pets of the same character share resources. YimyWalk is maintained and released from `mikufilck/YimyWalk`. The Git history credits the project's earlier contributors. [Architecture](docs/ARCHITECTURE.md) · [Repository index](docs/INDEX.md)

The Windows x64 build uses the .NET 8 SDK. The bootstrap script installs the SDK specified in `global.json` locally. The publishing script uses the repository version and runs the tests.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/bootstrap-dotnet.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish-yimywalk.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/test-release-package.ps1 -Path artifacts/publish/yimywalk-win-x64
```

Contributions are welcome. For desktop behavior changes, include the app version, Windows version, display scaling, and steps to reproduce. [Pull requests](https://github.com/mikufilck/YimyWalk/pulls) · [Testing guide](docs/TESTING.md) · [Verification records](docs/STATUS.md)

Report security vulnerabilities privately. [Security policy](.github/SECURITY.md)

## Noncommercial terms

The source is available for noncommercial use, study, and modification. **Commercial use, sales, paid distribution, and commercial bundling require prior written permission from the relevant rights holders.** Earlier contributions, character assets, marks, and third-party dependencies are subject to their applicable terms. [Project terms](LICENSE.md) · [Third-party notices](THIRD_PARTY_NOTICES.md)

**The original Yimy color and line-art sprites ship with the official YimyWalk package.** Reposting the originals, publishing edited versions, or redistributing packages that include them requires separate permission from the artwork rights holders. To share the app, link to the [official releases](https://github.com/mikufilck/YimyWalk/releases).
