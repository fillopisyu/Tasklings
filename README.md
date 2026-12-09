# Tasklings

Tiny pixel creatures that live on top of your Windows taskbar, and a long-haired knight who takes them on one at a time.

![Tasklings on the taskbar](docs/taskbar.png)

The creatures wander along the top edge of the taskbar. Alp, the knight, challenges them one by one: sword combos, a flame slash when it's ready, a jump that ends in a ground slam. If he loses, he's back a few seconds later. Everything sits above your windows but never gets in the way of your clicks. Empty pixels pass the mouse straight through to whatever is underneath.

![A duel](docs/duel.png)

## Install

1. Download `Tasklings.exe` from the [Releases](../../releases/latest) page.
2. Put it somewhere permanent, like `C:\Programs\Tasklings\`. If you leave it in Downloads and clean that folder later, it won't be able to start with Windows.
3. Double-click it.

No .NET or anything else to install. It's a single file.

**"Windows protected your PC":** The exe isn't code-signed, so SmartScreen may warn you the first time. Click **More info → Run anyway**. The source is all here if you'd rather build it yourself (see below).

### Starting with Windows

On first launch it adds itself to startup, so it'll be there every time you log in. To turn that off, right-click the tray icon and uncheck **Start with Windows**.

If you move the exe to another folder, just open it once from the new place and the startup entry follows it.

## Using it

It lives in the notification area next to the clock, as a small slime icon.

| Do this | What happens |
|---|---|
| Hover a creature | Shows its name and level |
| Drag a creature and let go | You throw it. Anything it hits gets dizzy |
| Click a creature | It gets a short power boost |
| Click the knight | Flame slash |
| Right-click a character or the tray icon | Opens the menu |
| Left-click the tray icon | Pause / resume |

The menu has:

- **Summon a creature**
- **Max creatures:** 3, 5 or 8, so the bar never gets crowded
- **Damage numbers:** off by default, only crits show. Turn it on to see every hit
- **Peace mode:** no fighting, creatures trade hearts instead
- **Pause**
- **Start with Windows**

When a fullscreen game or video is running, it hides and stops until you're back.

## Resource use

Measured on my machine (2560×1440, Windows 11):

- CPU: about 0.05% of total
- Memory: about 60 MB working set, 21 MB private

It draws 20 frames per second when things are quiet and 30 during fights. There's no game engine or browser underneath. Everything is drawn by hand into a single layered window.

## Uninstall

1. In the menu, uncheck **Start with Windows**, then **Quit**.
2. Delete `Tasklings.exe`.
3. To remove settings too, delete `%AppData%\Tasklings`.

## Building from source

Requires the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).

```powershell
git clone https://github.com/fillopisyu/Tasklings.git
cd Tasklings
dotnet run -c Release
```

Single-file exe:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

You'll get `publish\Tasklings.exe`, around 46 MB.

### Where things are

| File | What's in it |
|---|---|
| `Overlay.cs` | The transparent window over the taskbar, frame loop, mouse input |
| `World.cs` | Creatures, fight rules, particles, drawing |
| `Hero.cs` | The knight: skeletal animation, moves, hair and headband physics |
| `Art.cs` | Creature sprites, built from text rows |
| `Pixel.cs` | Pixel canvas, sprite builder, 3×5 pixel font |
| `Program.cs` | Settings, tray menu, startup entry |
| `Native.cs` | Win32 calls |

Two preview commands render the art to a PNG:

```powershell
Tasklings.exe --hero knight.png         # every knight move, frame by frame
Tasklings.exe --preview creatures.png   # creature sprites
```

![Knight moves](docs/knight-moves.png)

## Similar projects

Desktop pets go back a long way. A few worth a look:

- [eSheep / desktopPet](https://github.com/Adrianotiger/desktopPet), the sheep that has been walking on windows since the 90s
- [Shimeji](https://alternativeto.net/software/shimeji), mascots that climb, fall and multiply across your screen
- [DesktopRat](https://github.com/TomaPope/DesktopRat), a rat that hangs out on the taskbar
- [Taskbar Cat](https://windhawk.net/mods/taskbar-cat), a taskbar cat for Windhawk

What Tasklings adds is the fighting. Creatures have levels, health and their own attacks, and the knight fights back with a real combo system.

## Requirements

Windows 10 or 11, 64-bit.
