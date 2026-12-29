# RedTime

**See where your time goes, in every game and every app.**

RedTime is a time tracker for Windows. It measures how long you spend in your games and your software, wherever they come from. It runs quietly in the background and opens when you want to look at your numbers.

![The home page: what is running now, the total for the month and a chart by day](docs/images/home.png)

> **Work in progress.** RedTime works today, but there is no installer yet. For now, you can [build it from source](#build-from-source).

## What works today

- **Automatic tracking.** Open a game or an app and the clock starts. Close it and the clock stops.
- **The right game, even in an emulator.** When one emulator runs several games, each game gets its own time. If an emulator isn't recognized, you can teach RedTime how to read its window title.
- **Ready out of the box.** Popular games, emulators, creative tools and AI apps are recognized by name.
- **You decide what gets tracked.** After you have used an unknown app for a minute, it waits in an inbox. Mark it as a game, software or an emulator, rename it, or remove it.
- **Two keys to sort your apps.** Point at an app and press `K` to keep it or `L` to stop counting it. A removed app keeps its time, so you can bring it back.
- **Time from before.** Add hours by hand, on a day, over a period or with no date. You can also import the playtime your game library already recorded, without counting anything twice.
- **Two ways to count.** Count an app for as long as it is open, or only while you are actually using it.
- **Statistics.** By day, week, month, year, all time, or any date range, with a chart, a ranking and a comparison with the previous period. You choose the first day of the week.
- **Groups.** Sort your apps into groups such as Photography, Gaming or School, and see how much time goes to each one. An app can be in several groups.
- **A page for each app.** Its totals, its sessions and its own settings. Rename it, change its picture, or merge it with another one.
- **A journal you can correct.** Edit or delete a session, and undo it if you change your mind. Unusually long sessions are flagged.
- **English and French.** RedTime follows the language of Windows, and you can change it in the settings.
- **Keyboard and screen readers.** Every page works without a mouse, and at display scales from 100 to 200%.
- **Backups and export.** RedTime keeps a daily copy of your data that you can restore, and exports everything to CSV or JSON.
- **Pause.** Stop counting for a while without closing RedTime.
- **Very light.** The part that runs while you play uses less than 5 MB of memory. The window is a separate program that goes away when you close it.

| Groups | A page for each app |
|---|---|
| ![The time spent in each group this month](docs/images/groups.png) | ![The totals, the chart and the sessions of one game](docs/images/app.png) |

*Screenshots with sample data.*

## Coming next

- An installer that does not need administrator rights
- Updates from the settings, only when you ask for them

## How time is counted

| | Counted by default |
|---|---|
| **Games** | The whole time the game is open |
| **Games in an emulator** | The same, credited to the game instead of the emulator |
| **Software** | Only while its window is in front and you are active |

You can change this for all software at once, or for any single game or app. RedTime always records both open time and active time, so the change also applies to your past sessions.

Nothing is counted while the computer is asleep or locked.

## Privacy

Everything stays on your computer, in a single file. There is no account, no server and no telemetry. RedTime never modifies your games or reads their memory, and it does not need administrator rights. Importing playtime only reads files that are already on your computer.

## Build from source

You need Windows 10 or 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/ouicmoijim/RedTime.git
cd RedTime
dotnet run --project src/RedTime.Agent
```

The optimized version also needs the Visual Studio C++ build tools. It is created in `artifacts/RedTime`:

```powershell
./build/publish.ps1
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
| Texts, in English and French | `Strings.cs` in `src/RedTime.App` and `src/RedTime.Agent` |
| Apps and emulators recognized by name | `src/RedTime.Core/Apps/KnownApps.cs` |
| How time is counted | `src/RedTime.Core/Tracking` |
| Statistics | `src/RedTime.Core/Statistics` |

Run `dotnet test` after a change: every counting rule has a test.

If you share your own installer, change three values first, so that it does not mix with this one: the update address in `src/RedTime.App/UpdateClient.cs`, `--packId` in `build/package.ps1`, and the data folder name in `src/RedTime.Platform/DataFolder.cs`.

Fixed a bug or added something others would enjoy? Pull requests are welcome.

## Under the hood

RedTime is written in C# on .NET 10. A small background agent, compiled to native code, does the tracking. The window uses WPF, and the data is stored in SQLite.

The design documents and code comments are in French: [detailed plan](docs/PLAN.md), [project rules](CLAUDE.md).

## License

[MIT](LICENSE). Use it, change it and share it, even in a commercial product. Just keep the license text with it. The components RedTime relies on are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
