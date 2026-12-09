# Tasklings

Tiny pixel creatures that live on top of your Windows taskbar, and a knight who duels them one at a time.

**Works on Windows 10 and Windows 11** (64-bit) · one-click install · no admin rights needed

![Tasklings running on the Windows 11 taskbar](docs/demo.gif)

They walk along the top edge of the taskbar while you work. Alp, the knight, picks a fight with one of them, wins or loses, and moves on to the next. It's there when you glance down and out of the way when you don't: clicks go straight through to whatever is underneath.

## Install

1. Download **[Tasklings.exe](../../releases/latest/download/Tasklings.exe)**.
2. Double-click it.

That's all. Tasklings installs itself for your user account (no admin rights needed), adds a Start menu entry, and starts with Windows from now on. The creatures show up on your taskbar a moment later.

> **Windows protected your PC?** The app isn't code-signed yet, so SmartScreen may show this the first time. Click **More info**, then **Run anyway**.

To update, download the new version and double-click it again. Your settings are kept.

## The cast

![Shroom, Ember, Buzz and Alp](docs/closeup.png)

| | |
|---|---|
| **Alp** | The knight. Sword combos, a dash, a flame slash and a ground slam. Gets stronger with every win. |
| **Slime** | Bounces in and body-slams. |
| **Shroom** | Carries a tiny sword and knows how to use it. |
| **Ember** | Keeps its distance and throws fireballs. |
| **Rockhead** | Slow, tough, hits hard enough to shake the screen. |
| **Buzz** | Fast, fragile, never stops moving. |

Creatures level up when they win. The strongest one gets a crown. Whoever steps up to fight Alp is matched to his level, so a duel stays a real back-and-forth at level 40 just like at level 1.

## Things you can do

| Do this | What happens |
|---|---|
| Hover a creature | See its name and level |
| Drag a creature and let go | Throw it. Whatever it hits gets dizzy |
| Click a creature | Give it a short power boost |
| Click the knight | Flame slash |
| Right-click any character, or the tray icon | Open the menu |
| Left-click the tray icon | Pause / resume |

From the menu you can summon a creature, set how many roam on their own (3, 5 or 8), turn on damage numbers, switch to peace mode (no fighting, just hearts), pause, stop it from starting with Windows, or uninstall it.

When a fullscreen game or video is running, Tasklings hides and waits until you're back.

## Light on your PC

On a 2560×1440 Windows 11 machine it uses about **0.05% CPU** and **60 MB of memory**. It draws 20 frames a second when things are calm and 30 during fights, with no game engine or browser underneath.

## Uninstall

Pick whichever is easiest. All three do the same thing: they remove the app, its Start menu entry, the startup entry and its settings.

**From the tray icon (easiest)**

1. Click the **^** arrow next to the clock, bottom right.
2. Right-click the Tasklings icon (the green slime).
3. Choose **Uninstall Tasklings…** and confirm.

**From Control Panel**

1. Press **Win + R**, type `appwiz.cpl` and press Enter.
2. Find **Tasklings** in the list, double-click it and confirm.

**From PowerShell**

```powershell
& "$env:LOCALAPPDATA\Programs\Tasklings\Tasklings.exe" --uninstall
```

> **Not in Settings → Apps?** Some Windows 11 builds are slow to show newly installed apps under Settings → Apps → Installed apps. Use one of the ways above; Control Panel always lists Tasklings.

## FAQ

**Does it work on macOS or Linux?**

No. Tasklings draws directly on top of the Windows taskbar using Windows APIs, so it's Windows only.

**Which versions of Windows?**

Windows 11 and Windows 10 (version 1607 or newer), 64-bit. Windows 7 and 8 aren't supported.

**I don't want it to start with Windows.**

Right-click the tray icon and uncheck **Start with Windows**. You can still open it from the Start menu whenever you like.

**Will it get in the way of games or videos?**

No. When something goes fullscreen, Tasklings hides and pauses itself.

**My taskbar is on the side / set to auto-hide.**

The creatures walk along the bottom edge of your main screen either way.

**Does it go online or collect anything?**

No. It has no network code at all.

**Will the creatures fill up my taskbar?**

No. New ones only appear until the number you picked in **Max creatures** is reached. Summoning by hand stops at 12, peace mode included.

**Do levels go up forever?**

They stop at 50. Levels start fresh each time Tasklings starts. Creatures that challenge the knight scale to his level, so fights don't turn into one-hit wins as he gets stronger.

**Where are the files?**

The app is in `%LocalAppData%\Programs\Tasklings`, settings are in `%AppData%\Tasklings`.

## Building from source

Requires the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).

```powershell
git clone https://github.com/fillopisyu/Tasklings.git
cd Tasklings
dotnet run -c Release
```

Running from the build folder doesn't install anything. To make the single-file exe that's on the Releases page:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

Add `--portable` when launching the exe if you want to run it from wherever it is, without installing.

| File | What's in it |
|---|---|
| `Overlay.cs` | The click-through window over the taskbar, frame loop, mouse input |
| `World.cs` | Creatures, fight rules, particles, drawing |
| `Hero.cs` | The knight: skeletal animation, moves, hair and headband physics |
| `Art.cs` | Creature sprites, built from text rows |
| `Pixel.cs` | Pixel canvas, sprite builder, 3×5 pixel font |
| `Installer.cs` | Per-user install, Start menu entry, uninstall |
| `Program.cs` | Settings, tray menu, startup entry |
| `Showcase.cs` | Renders the GIF above and the app icon |
| `Native.cs` | Win32 calls |

<details>
<summary>Every knight move, frame by frame</summary>

![Knight moves](docs/knight-moves.png)

</details>

## Requirements

Windows 10 (1607 or newer) or Windows 11, 64-bit.
