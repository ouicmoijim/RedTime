#:project ../src/RedTime.Platform/RedTime.Platform.csproj
#:property TargetFramework=net10.0-windows
#:property PublishAot=false

// Remplit une base neuve avec cinq ans de données inventées, pour le développement et les captures d'écran.
// dotnet run tools/SampleData.cs -- .devdata

using Microsoft.Data.Sqlite;
using RedTime.Core.Apps;
using RedTime.Platform.Storage;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage : dotnet run tools/SampleData.cs -- <dossier de données>");
    return 1;
}

var folder = Path.GetFullPath(args[0]);
Directory.CreateDirectory(folder);
var path = Path.Combine(folder, "redtime.db");
if (File.Exists(path))
{
    // Ne jamais mêler des heures inventées à de vraies.
    Console.Error.WriteLine($"{path} existe déjà. Choisis un dossier sans base.");
    return 1;
}

using var db = Database.Open(path);
var catalog = new AppCatalog(db);
var random = new Random(20261228);

// Nom, type, exécutable, première année (0 = il y a cinq ans), heures par jour d'utilisation, jours par semaine.
(string Name, AppKind Kind, string? Exe, double From, double To, double Hours, double PerWeek)[] plan =
[
    ("Crimson Harbor", AppKind.Game, null, 0, 2.2, 1.6, 2.5),
    ("Paper Kingdoms", AppKind.Game, null, 0.4, 5, 1.1, 1.2),
    ("Starfall Drifters", AppKind.Game, null, 1.1, 5, 2.1, 2.2),
    ("Moss & Iron", AppKind.Game, null, 2.4, 3.6, 2.4, 2.0),
    ("The Quiet Orchard", AppKind.Game, null, 3.1, 5, 1.3, 1.4),
    ("Neon Tides", AppKind.Game, null, 4.2, 5, 1.9, 2.6),
    ("Lantern Road", AppKind.Game, null, 4.7, 5, 1.7, 2.2),
    ("Bramble Kart", AppKind.Game, null, 1.8, 5, 0.6, 0.8),
    ("Lightroom Classic", AppKind.Software, "Lightroom.exe", 0, 5, 2.0, 2.0),
    ("Blender", AppKind.Software, "blender.exe", 2.0, 5, 1.8, 1.1),
    ("Visual Studio Code", AppKind.Software, "Code.exe", 0.8, 5, 2.4, 3.2),
    ("Word", AppKind.Software, "WINWORD.EXE", 0, 5, 1.2, 1.6),
    ("Claude", AppKind.Software, "Claude.exe", 3.6, 5, 1.4, 3.0),
    ("Reaper", AppKind.Software, "reaper.exe", 1.5, 4.1, 1.5, 0.7),
];

var today = DateTime.Today;
var first = today.AddYears(-5);
var sessions = 0;
using (var transaction = db.BeginTransaction())
{
    using var addSession = Command("INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc) VALUES ($a, $b, $c, $c) RETURNING id", transaction);
    using var addSpan = Command("INSERT INTO active_spans (session_id, start_utc, end_utc) VALUES ($a, $b, $c)", transaction);
    foreach (var (name, kind, exe, from, to, hours, perWeek) in plan)
    {
        using var add = Command("INSERT INTO apps (kind, name, status, created_utc) VALUES ($a, $b, 'tracked', $c) RETURNING id", transaction);
        var id = Run(add, kind == AppKind.Game ? "game" : "software", name, Unix(first));
        if (exe is not null)
        {
            using var match = Command("INSERT INTO app_matchers (app_id, type, value) VALUES ($a, $b, $c) RETURNING id", transaction);
            Run(match, id, "exe", exe);
        }

        for (var day = first.AddDays(from * 365.25).Date; day < today && day < first.AddDays(to * 365.25 + 1); day = day.AddDays(1))
        {
            var weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            var season = 1 + (0.35 * Math.Cos((day.DayOfYear - 15) * 2 * Math.PI / 365));
            var chance = perWeek / 7 * season * (kind == AppKind.Game == weekend ? 1.5 : 0.8);
            if (random.NextDouble() > chance)
            {
                continue;
            }

            var length = TimeSpan.FromHours(hours * (0.3 + (random.NextDouble() * 1.4)));
            var start = day.AddHours(kind == AppKind.Game ? 18 + (random.NextDouble() * 5) : 8 + (random.NextDouble() * 9));
            if (start + length > DateTime.Now)
            {
                continue;
            }

            var session = Run(addSession, id, Unix(start), Unix(start + length));
            sessions++;

            // Un jeu garde le premier plan; un logiciel est quitté et repris.
            for (var at = start; at < start + length;)
            {
                var active = TimeSpan.FromMinutes(kind == AppKind.Game ? 240 : 4 + (random.NextDouble() * 22));
                var end = at + active < start + length ? at + active : start + length;
                Run(addSpan, session, Unix(at), Unix(end));
                at = end.AddMinutes(1 + (random.NextDouble() * 7));
            }
        }
    }

    transaction.Commit();
}

// De quoi essayer K et L plusieurs fois de suite.
string[] waiting = ["Sketchnote", "Tidebound", "Music Player", "Photo Viewer", "Web Browser"];
using (var transaction = db.BeginTransaction())
{
    using var add = Command("INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc) VALUES ($a, $b, $c, $c) RETURNING id", transaction);
    using var span = Command("INSERT INTO active_spans (session_id, start_utc, end_utc) VALUES ($a, $b, $c) RETURNING id", transaction);
    foreach (var (name, i) in waiting.Select((n, i) => (n, i)))
    {
        using var app = Command("INSERT INTO apps (kind, name, status, created_utc) VALUES ('software', $a, 'pending', $c) RETURNING id", transaction);
        var id = Run(app, name, string.Empty, Unix(today));
        using var match = Command("INSERT INTO app_matchers (app_id, type, value) VALUES ($a, 'exe', $b) RETURNING id", transaction);
        Run(match, id, name.Replace(" ", string.Empty).ToLowerInvariant() + ".exe", string.Empty);
        var start = today.AddDays(-1).AddHours(10 + i);
        var session = Run(add, id, Unix(start), Unix(start.AddMinutes(35 + (20 * i))));
        Run(span, session, Unix(start), Unix(start.AddMinutes(20 + (10 * i))));
    }

    transaction.Commit();
}

Console.WriteLine($"{plan.Length} apps et {sessions} sessions dans {path}. {waiting.Length} autres apps attendent dans « À classer ».");
return 0;

SqliteCommand Command(string sql, SqliteTransaction transaction)
{
    var command = new SqliteCommand(sql, db, transaction);
    command.Parameters.Add(new SqliteParameter("$a", null));
    command.Parameters.Add(new SqliteParameter("$b", null));
    command.Parameters.Add(new SqliteParameter("$c", null));
    return command;
}

static long Run(SqliteCommand command, object a, object b, object c)
{
    (command.Parameters[0].Value, command.Parameters[1].Value, command.Parameters[2].Value) = (a, b, c);
    return command.ExecuteScalar() is long id ? id : 0;
}

static long Unix(DateTime local) => new DateTimeOffset(local).ToUnixTimeSeconds();
