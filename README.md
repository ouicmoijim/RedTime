# RedTime

**See where your time goes, in every game and every app.**

RedTime is a time tracker for Windows. It measures how long you spend in your games and your software, wherever they come from. It runs quietly in the background and opens when you want to look at your numbers.

> **Work in progress.** Tracking works today, but there is no installer yet and the interface is only available in French. For now, you can [build it from source](#build-from-source).

## What works today

- **Automatic tracking.** Open a game or an app and the clock starts. Close it and the clock stops.
- **The right game, even in an emulator.** When one emulator runs several games, each game gets its own time. If an emulator isn't recognized, you can teach RedTime how to read its window title.
- **You decide what gets tracked.** After you have used an unknown app for a minute, it waits in an inbox. Mark it as a game, software or an emulator, or ignore it.
- **Two ways to count.** Count an app for as long as it is open, or only while you are actually using it.
- **Very light.** The part that runs while you play uses about 3 MB of memory. The window is a separate program that goes away when you close it.

## Coming next

- Statistics by day, week, month, year, all time, or any date range
- A library with a page for each game and app
- A journal where you can correct or remove a session
- Adding time from before you installed RedTime
- Backups, export and an installer

## How time is counted

| | Counted by default |
|---|---|
| **Games** | The whole time the game is open |
| **Games in an emulator** | The same, credited to the game instead of the emulator |
| **Software** | Only while its window is in front and you are active |

You can change this for software, either all at once or app by app. RedTime always records both open time and active time, so the change also applies to your past sessions.

Nothing is counted while the computer is asleep or locked.

## Privacy

Everything stays on your computer, in a single file. There is no account, no server and no telemetry. RedTime never modifies your games or reads their memory, and it does not need administrator rights.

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

## Under the hood

RedTime is written in C# on .NET 10. A small background agent, compiled to native code, does the tracking. The window uses WPF, and the data is stored in SQLite.

The design documents and code comments are in French: [detailed plan](docs/PLAN.md), [project rules](CLAUDE.md).
