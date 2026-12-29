using Microsoft.Data.Sqlite;
using RedTime.Core.Apps;
using RedTime.Platform.Steam;

namespace RedTime.Platform.Storage;

/// <summary>Ce qu'un import changerait pour une app.</summary>
/// <param name="AppId"><c>null</c> si RedTime ne connaît pas encore ce titre.</param>
/// <param name="SteamIds">Plusieurs si des jeux Steam ont été fusionnés dans RedTime.</param>
/// <param name="Tracked">Temps que RedTime a déjà compté lui-même, hors émulateur.</param>
/// <param name="Imported">Ce que l'import précédent avait ajouté.</param>
/// <param name="HasManual">L'utilisateur a aussi ajouté du temps à la main : ce sont peut-être les mêmes heures.</param>
public sealed record SteamImportLine(
    long? AppId, string Name, AppKind Kind, IReadOnlyList<int> SteamIds, TimeSpan Steam, TimeSpan Tracked, TimeSpan Imported, bool HasManual, bool IsRemoved)
{
    /// <summary>Le total de RedTime égale alors celui de Steam, même après plusieurs imports.</summary>
    public TimeSpan ToAdd => Steam > Tracked ? Steam - Tracked : TimeSpan.Zero;

    public bool IsUpToDate => ToAdd == Imported && !IsRemoved;
}

/// <summary>État avant un import, pour pouvoir l'annuler.</summary>
public sealed class SteamImportBackup
{
    internal List<long> Created { get; } = [];

    internal List<(long AppId, long? Seconds)> Entries { get; } = [];

    internal List<AppChoice> Choices { get; } = [];
}

/// <summary>Reprend les heures de Steam. Un import remplace le précédent, il ne s'y additionne jamais.</summary>
public sealed class SteamImporter(SqliteConnection connection, AppEditor apps)
{
    public IReadOnlyList<SteamImportLine> Plan(IReadOnlyList<SteamPlaytime> playtimes)
    {
        var lines = new List<SteamImportLine>();
        var byApp = new Dictionary<long, int>();
        var games = ByName(AppKind.Game);
        var software = ByName(AppKind.Software);
        foreach (var title in playtimes)
        {
            var name = AppName.Clean(title.Name ?? string.Empty);
            name = name.Length > 0 ? name : $"Steam {title.AppId}";

            // Même règle que l'agent : par numéro Steam, sinon une app du même nom et du même type.
            var byName = title.Kind == AppKind.Software ? software : games;
            if ((Find(title.AppId) ?? (byName.TryGetValue(name, out var same) ? same : null)) is not { } appId)
            {
                lines.Add(new SteamImportLine(
                    null, name, title.Kind, [title.AppId], title.Played, TimeSpan.Zero, TimeSpan.Zero, false, false));
            }
            else if (byApp.TryGetValue(appId, out var at))
            {
                // Deux titres Steam réunis dans une seule app.
                lines[at] = lines[at] with { SteamIds = [.. lines[at].SteamIds, title.AppId], Steam = lines[at].Steam + title.Played };
            }
            else
            {
                byApp.Add(appId, lines.Count);
                lines.Add(Known(appId, title));
            }
        }

        return lines;
    }

    public SteamImportBackup Apply(IEnumerable<SteamImportLine> lines)
    {
        var backup = new SteamImportBackup();
        using var transaction = connection.BeginTransaction(deferred: false);
        foreach (var line in lines)
        {
            long id;
            if (line.AppId is { } known)
            {
                id = known;
                backup.Choices.Add(apps.ChoiceOf(id, transaction)!);
                backup.Entries.Add((id, line.Imported > TimeSpan.Zero ? (long)line.Imported.TotalSeconds : null));

                // Une app retirée du compteur revient : l'utilisateur vient de la cocher.
                Execute(
                    transaction,
                    "UPDATE apps SET status = 'tracked', removed_from = NULL, steam_appid = coalesce(steam_appid, $value) WHERE id = $id",
                    id,
                    line.SteamIds[0]);
            }
            else
            {
                id = Create(transaction, line);
                backup.Created.Add(id);
            }

            SetEntry(transaction, id, (long)line.ToAdd.TotalSeconds);
        }

        transaction.Commit();
        return backup;
    }

    public void Undo(SteamImportBackup backup)
    {
        using (var transaction = connection.BeginTransaction(deferred: false))
        {
            foreach (var (id, seconds) in backup.Entries)
            {
                SetEntry(transaction, id, seconds ?? 0);
            }

            foreach (var id in backup.Created)
            {
                SetEntry(transaction, id, 0);

                // Un jeu lancé depuis l'import garde sa fiche et son temps.
                Execute(
                    transaction,
                    """
                    DELETE FROM apps WHERE id = $id
                      AND NOT EXISTS (SELECT 1 FROM sessions WHERE app_id = $id)
                      AND NOT EXISTS (SELECT 1 FROM manual_entries WHERE app_id = $id)
                    """,
                    id,
                    0);
            }

            transaction.Commit();
        }

        foreach (var choice in backup.Choices)
        {
            apps.Undo(choice);
        }
    }

    private SteamImportLine Known(long appId, SteamPlaytime title)
    {
        using var command = connection.CreateCommand();

        // Une session en cours n'est pas encore dans les chiffres de Steam : elle s'ajoutera des deux côtés.
        command.CommandText = """
            SELECT a.name, a.kind, a.status = 'ignored',
              coalesce((SELECT sum(end_utc - start_utc) FROM sessions
                        WHERE app_id = a.id AND host_app_id IS NULL AND end_utc IS NOT NULL
                          AND (a.status <> 'ignored' OR a.removed_from IS NOT NULL)), 0),
              coalesce((SELECT seconds FROM manual_entries WHERE app_id = a.id AND source = 'steam'), 0),
              EXISTS (SELECT 1 FROM manual_entries WHERE app_id = a.id AND source = 'manual')
            FROM apps a WHERE a.id = $id
            """;
        command.Parameters.AddWithValue("$id", appId);
        using var reader = command.ExecuteReader();
        reader.Read();
        return new SteamImportLine(
            appId,
            reader.GetString(0),
            reader.GetString(1) == "software" ? AppKind.Software : AppKind.Game,
            [title.AppId],
            title.Played,
            TimeSpan.FromSeconds(reader.GetInt64(3)),
            TimeSpan.FromSeconds(reader.GetInt64(4)),
            reader.GetBoolean(5),
            reader.GetBoolean(2));
    }

    /// <summary>Apps sans numéro Steam. La comparaison se fait ici : SQLite ne sait pas que « É » est un « é » majuscule.</summary>
    private Dictionary<string, long> ByName(AppKind kind)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, name FROM apps
            WHERE steam_appid IS NULL AND merged_into IS NULL AND kind = $kind
            ORDER BY status = 'ignored', id
            """;
        command.Parameters.AddWithValue("$kind", AppCatalog.ToText(kind));
        using var reader = command.ExecuteReader();
        var result = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            result.TryAdd(AppName.Clean(reader.GetString(1)), reader.GetInt64(0));
        }

        return result;
    }

    private long? Find(int steamId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT coalesce(merged_into, id) FROM apps WHERE steam_appid = $steam";
        command.Parameters.AddWithValue("$steam", steamId);
        return command.ExecuteScalar() as long?;
    }

    private long Create(SqliteTransaction transaction, SteamImportLine line)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO apps (kind, name, status, steam_appid, created_utc) VALUES ($kind, $name, 'tracked', $steam, $now) RETURNING id
            """;
        command.Parameters.AddWithValue("$kind", AppCatalog.ToText(line.Kind));
        command.Parameters.AddWithValue("$name", line.Name);
        command.Parameters.AddWithValue("$steam", line.SteamIds[0]);
        command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        return (long)command.ExecuteScalar()!;
    }

    private void SetEntry(SqliteTransaction transaction, long appId, long seconds)
    {
        Execute(transaction, "DELETE FROM manual_entries WHERE app_id = $id AND source = 'steam'", appId, 0);
        if (seconds > 0)
        {
            Execute(
                transaction,
                """
                INSERT INTO manual_entries (app_id, source, dating, seconds, created_utc)
                VALUES ($id, 'steam', 'undated', $value, unixepoch())
                """,
                appId,
                seconds);
        }
    }

    private void Execute(SqliteTransaction transaction, string sql, long id, long value)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
#pragma warning disable CA2100 // Les textes SQL sont les constantes ci-dessus.
        command.CommandText = sql;
#pragma warning restore CA2100
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$value", value);
        command.ExecuteNonQuery();
    }
}
