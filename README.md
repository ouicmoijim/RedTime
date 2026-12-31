# RedTime

**See where your time goes, in every game and every app.**

RedTime is a time tracker for Windows. It measures how long you spend in your games and your software, wherever they come from. It runs quietly in the background and opens when you want to look at your numbers.
This app is AI made, human tested. This is why all the code is shared and I encourage you to modify it. 

![The home page: the app in front now, the screen time for the month and a chart by day](docs/images/home.png)

Tick **Essential mode** next to the chart to keep only what matters: the app you are using, your screen time today and the chart. The numbers grow with the window, so you can leave it open on another screen.

![Essential mode: the app in front with its running time, the screen time today and the chart](docs/images/essential.png)

## Download

**[Download RedTime for Windows](https://github.com/ouicmoijim/RedTime/releases/latest/download/RedTimeApp-win-Setup.exe)** (about 78 MB)

You need Windows 10 or 11, 64-bit. Open the file, and RedTime installs itself and starts counting. It does not ask for administrator rights, and there is nothing else to install.

- **Updates:** open the settings and choose **Check for updates**. RedTime never looks for one on its own, unless you turn that on.
- **Uninstall:** use the Windows settings, like any other app. RedTime asks if you want to keep your recorded time.

What changed in each version is on the [releases page](https://github.com/ouicmoijim/RedTime/releases).

### Why Windows shows a warning

The installer is not digitally signed. A signing certificate has to be paid for every year, and RedTime is a free project. Without one, Windows does not know who made the file, so it shows "Windows protected your PC" the first time you open it.

To continue, select **More info**, then **Run anyway**. Your browser may also ask if you want to keep the file. If Smart App Control is on, Windows may block the installer without offering a way to continue.

Download RedTime only from this page. The installer is built by GitHub from the code you see here, with [these steps](.github/workflows/release.yml). You can also [build it yourself](#build-from-source).

## Features

- **Automatic tracking.** Open a game or an app and the clock starts. Close it and the clock stops.
- **The right game, even in an emulator.** When one emulator runs several games, each game gets its own time. If an emulator isn't recognized, you can teach RedTime how to read its window title. A few emulators never show the name of the game: their time stays with the emulator.
- **Ready out of the box.** Popular games, emulators, creative tools and AI apps are recognized by name.
- **Everything counts from the start.** Games, software, launchers, browsers, even the folders you open: whatever shows a window is tracked, with nothing to set up.
- **Ignore what you don't care about.** Every app has an Ignore button, or point at it and press `L`. An ignored app keeps its time, so you can bring it back.
- **Time from before.** Add hours by hand, on a day, over a period or with no date. You can also import the playtime your game library already recorded, without counting anything twice.
- **Your real screen time.** The home page adds up the time each app spent in front of you, so apps open at the same time are never counted twice.
- **Two times for every app.** Open an app's page to see how long it was in front, and how long it was simply open.
- **Statistics.** By day, week, month, year, all time, or any date range, with a chart, a ranking and a comparison with the previous period. You choose the first day of the week.
- **Essential mode.** One app, one clock, today's screen time and the chart. When nothing is in front, you see the last app you used. RedTime remembers your choice.
- **Room for your numbers.** The menu stays out of sight. Move the mouse to the left edge, or use the button at the top left, and it slides in.
- **Starts with Windows, if you want.** Quietly in the background, or with its window open.
- **Groups.** Sort your apps into groups such as Photography, Gaming or School, and see how much time goes to each one. An app can be in several groups.
- **A page for each app.** Its two times, its sessions and its own settings. Rename it, change its picture, or merge it with another one.
- **Your day at a glance.** The History page draws each day from midnight to midnight, with the app in front of you at every moment. You can see when you worked, when you played and when you took a break.
- **Your year in review.** Your busiest month, longest session, longest streak and most used apps, on one page. Save it as an image if you want to share it.
- **A history you can correct.** Edit or delete a session, and undo it if you change your mind. Unusually long sessions are flagged.
- **English and French.** RedTime follows the language of Windows, and you can change it in the settings.
- **Keyboard and screen readers.** Every page works without a mouse, and at display scales from 100 to 200%.
- **Backups and export.** RedTime keeps a daily copy of your data that you can restore, and exports everything to CSV or JSON.
- **Pause.** Stop counting for a while without closing RedTime.
- **Very light.** The part that runs while you play uses less than 5 MB of memory. The window is a separate program that goes away when you close it.

| Groups | A page for each app |
|---|---|
| ![The time spent in each group this month](docs/images/groups.png) | ![The time one app spent in front and the time it was open, with a chart and its sessions](docs/images/app.png) |

| Your day at a glance | Your year, as an image |
|---|---|
| ![One day from midnight to midnight, with a block for each app, above the list of sessions](docs/images/day.png) | ![A summary of the year: screen time, busiest month, longest session, longest streak, a chart by month and the five most used apps](docs/images/year.png) |

*Screenshots with sample data.*

## Coming next

- A Linux version. It is being built in the [`linux` branch](https://github.com/ouicmoijim/RedTime/tree/linux) and is not ready to use yet

New features will arrive as updates.

## How time is counted

RedTime measures two times for every app:

| | What it means | Where you see it |
|---|---|---|
| **In front** | Its window is the one you are using | Everywhere. Added together, it is your screen time |
| **Open** | It is running, even behind another window | On the page of the app |

Editing photos while music plays? The photo editor gets the time in front, and the page of the music player still shows how long it was open. A game in an emulator gets both times instead of the emulator.

Software left in front stops counting after 5 minutes without keyboard or mouse, unless a video or a call keeps the screen on. You can change this delay, or choose **Never** to keep counting for as long as the software is in front. Games never pause this way, because Windows cannot see controllers.

Nothing is counted while the computer is asleep or locked.

## Privacy

Your data stays on your computer, in a single file. There is no account, no server and no telemetry. RedTime goes online for one thing only: to look for an update and download it, when you ask. The image of your year is saved where you choose, and it is never sent anywhere. RedTime never modifies your games or reads their memory, and it does not need administrator rights. Importing playtime only reads files that are already on your computer.

## Build from source

You need Windows 10 or 11, 64-bit, and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/ouicmoijim/RedTime.git
cd RedTime
dotnet run --project src/RedTime.Agent
```

The optimized version also needs the Visual Studio C++ build tools. It is created in `artifacts/RedTime`:

```powershell
./build/publish.ps1
```

To create the installer, in `Releases`:

```powershell
./build/package.ps1
```

To try RedTime without touching your own data, create five years of made-up sessions in a separate folder:

```powershell
dotnet run tools/SampleData.cs -- .devdata
dotnet run --project src/RedTime.Agent -- --data-dir .devdata
```

## Make it yours

RedTime is open source, and you are welcome to change it. Take the code, rework it to fit the way you play and work, and share your version if you like. You don't need to ask.

Good places to start:

| To change | Look in |
|---|---|
| Colors | `src/RedTime.App/Theme/Palette.xaml` |
| Animations | `src/RedTime.App/Controls/Motion.cs` |
| Texts, in English and French | `Strings.cs` in `src/RedTime.App` and `src/RedTime.Agent` |
| Apps and emulators recognized by name | `src/RedTime.Core/Apps/KnownApps.cs` |
| How time is counted | `src/RedTime.Core/Tracking` |
| Statistics | `src/RedTime.Core/Statistics` |

Run `dotnet test` after a change: every counting rule has a test.

If you share your own installer, change three values first, so that it does not mix with this one: the update address in `src/RedTime.App/UpdateClient.cs`, `--packId` in `build/package.ps1`, and the data folder name in `src/RedTime.Platform/DataFolder.cs`. Replace the [ocmj logo and name](TRADEMARKS.md) as well.

Found a bug? [Open an issue](https://github.com/ouicmoijim/RedTime/issues). Fixed one, or added something others would enjoy? Pull requests are welcome.

## Under the hood

RedTime is written in C# on .NET 10. A small background agent, compiled to native code, does the tracking. The window uses WPF, and the data is stored in SQLite.

The design documents and code comments are in French: [detailed plan](docs/PLAN.md), [project rules](CLAUDE.md).

## License

[MIT](LICENSE). Use it, change it and share it, even in a commercial product. Just keep the license text with it. The components RedTime relies on are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

The "ocmj" logo and name are the author's brand and are not covered by the MIT license. If you publish your own version, remove or replace them: [TRADEMARKS.md](TRADEMARKS.md) says where they are.

## About the author

RedTime is made by ocmj. See my other projects on [my website](https://jimtrepaniermartel.ocmj.workers.dev) (in French).
