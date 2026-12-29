using System.Globalization;
using Microsoft.Data.Sqlite;

namespace RedTime.Platform.Storage;

public enum BackupKind
{
    Daily,
    BeforeUpdate,
    BeforeRestore,
}

/// <summary>Une copie complète de la base.</summary>
public sealed record Backup(string Name, BackupKind Kind, DateTimeOffset Date, long Bytes);

/// <summary>
/// Copies de la base, dans le dossier « sauvegardes » à côté d'elle. Une par jour où quelque chose a changé,
/// plus une avant chaque opération qui remplace ou transforme les données.
/// </summary>
public static class Backups
{
    public const int DailyKept = 14;

    private const string DailyPrefix = "redtime-2";
    private const string BeforeUpdatePrefix = "redtime-avant-schema-";
    private const string BeforeRestorePrefix = "redtime-avant-restauration-";

    private static readonly TimeSpan s_releaseWait = TimeSpan.FromSeconds(5);

    /// <summary>De la plus récente à la plus ancienne.</summary>
    public static IReadOnlyList<Backup> List(string databasePath)
    {
        var folder = new DirectoryInfo(FolderOf(databasePath));
        return !folder.Exists ? [] :
        [
            .. folder.EnumerateFiles("redtime-*.db")
                .Where(f => f.Extension == ".db" && KindOf(f.Name) is not null)
                .Select(f => new Backup(f.Name, KindOf(f.Name)!.Value, f.LastWriteTimeUtc, f.Length))
                .OrderByDescending(b => b.Date),
        ];
    }

    /// <summary>Copie du jour. Rien n'est écrit si elle existe déjà, ou si rien n'a changé depuis la dernière.</summary>
    /// <param name="utcDay">En temps universel : l'agent n'a pas à charger les fuseaux horaires.</param>
    public static bool MakeDaily(SqliteConnection connection, string databasePath, DateOnly utcDay)
    {
        var name = string.Create(CultureInfo.InvariantCulture, $"redtime-{utcDay:yyyy-MM-dd}.db");
        var folder = FolderOf(databasePath);
        var last = List(databasePath).FirstOrDefault(b => b.Kind == BackupKind.Daily);
        // À la même date exactement, impossible de savoir lequel est venu après : une copie de trop vaut mieux qu'une de moins.
        if (File.Exists(Path.Combine(folder, name)) || (last is not null && last.Date > LastChange(databasePath)))
        {
            return false;
        }

        Copy(connection, Path.Combine(folder, name));

        // Le nom contient la date, donc son ordre est celui du temps.
        foreach (var old in List(databasePath).Where(b => b.Kind == BackupKind.Daily).OrderByDescending(b => b.Name, StringComparer.Ordinal).Skip(DailyKept))
        {
            File.Delete(Path.Combine(folder, old.Name));
        }

        return true;
    }

    /// <summary>
    /// Remet la base dans l'état d'une copie. Aucun programme ne doit l'avoir ouverte. L'état actuel est
    /// gardé dans une copie de plus, donc une restauration s'annule par une autre.
    /// </summary>
    /// <param name="wait">Temps laissé à l'autre programme pour lâcher la base. Cinq secondes par défaut.</param>
    public static void Restore(string databasePath, string name, TimeSpan? wait = null)
    {
        var folder = FolderOf(databasePath);
        var source = Path.Combine(folder, Path.GetFileName(name));
        Check(source);

        var incoming = $"{databasePath}.restauration";
        File.Copy(source, incoming, overwrite: true);
        try
        {
            CloseJournal(databasePath);
            var kept = Path.Combine(
                folder, string.Create(CultureInfo.InvariantCulture, $"{BeforeRestorePrefix}{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.db"));
            MoveWhenFree(databasePath, kept, wait ?? s_releaseWait);
            try
            {
                // Un journal resté là appartient à l'ancienne base : l'appliquer à la nouvelle l'abîmerait.
                MoveIfAny($"{databasePath}-wal", $"{kept}-wal");
                File.Delete($"{databasePath}-shm");
                File.Move(incoming, databasePath);
            }
            catch
            {
                MoveIfAny($"{kept}-wal", $"{databasePath}-wal");
                File.Move(kept, databasePath);
                throw;
            }

            // La date de la copie doit être celle de la restauration, pas celle du dernier changement.
            File.SetLastWriteTimeUtc(kept, DateTime.UtcNow);
        }
        finally
        {
            File.Delete(incoming);
        }
    }

    /// <summary>Avant de changer le schéma : les heures de l'utilisateur sont irremplaçables.</summary>
    internal static void MakeBeforeUpdate(SqliteConnection connection, string databasePath, int version)
    {
        var path = Path.Combine(
            FolderOf(databasePath), string.Create(CultureInfo.InvariantCulture, $"{BeforeUpdatePrefix}{version + 1}.db"));
        if (!File.Exists(path))
        {
            Copy(connection, path);
        }
    }

    internal static string FolderOf(string databasePath) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(databasePath))!, "sauvegardes");

    private static BackupKind? KindOf(string name) =>
        name.StartsWith(BeforeUpdatePrefix, StringComparison.Ordinal) ? BackupKind.BeforeUpdate
        : name.StartsWith(BeforeRestorePrefix, StringComparison.Ordinal) ? BackupKind.BeforeRestore
        : name.StartsWith(DailyPrefix, StringComparison.Ordinal) ? BackupKind.Daily
        : null;

    /// <summary>Dernière écriture. Le journal de SQLite, s'il n'est pas vide, est plus récent que la base.</summary>
    private static DateTimeOffset LastChange(string databasePath)
    {
        var journal = new FileInfo($"{databasePath}-wal");
        var changed = File.GetLastWriteTimeUtc(databasePath);
        return journal is { Exists: true, Length: > 0 } && journal.LastWriteTimeUtc > changed ? journal.LastWriteTimeUtc : changed;
    }

    private static void Copy(SqliteConnection connection, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var partial = $"{path}.{Environment.ProcessId}";
        File.Delete(partial);
        using var command = connection.CreateCommand();
        command.CommandText = "VACUUM INTO $path";
        command.Parameters.AddWithValue("$path", partial);
        command.ExecuteNonQuery();

        // L'agent reste ouvert des jours : il rend la mémoire que la copie a demandée.
        Database.Execute(connection, "PRAGMA shrink_memory");

        // L'autre programme a pu faire la même copie entre-temps : les deux se valent.
        File.Move(partial, path, overwrite: true);
    }

    /// <summary>Refuse une copie abîmée, ou faite par une version plus récente de RedTime.</summary>
    private static void Check(string path)
    {
        using var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA quick_check";
        var state = command.ExecuteScalar() as string;
        command.CommandText = "PRAGMA user_version";
        var version = Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        if (state != "ok" || version < 1 || version > Migrator.Embedded[^1].Version)
        {
            throw new InvalidDataException($"Copie inutilisable : {Path.GetFileName(path)}, schéma {version}, {state}");
        }
    }

    /// <summary>Range le journal dans la base. Si elle est abîmée, tant pis : elle est remplacée telle quelle.</summary>
    private static void CloseJournal(string databasePath)
    {
        try
        {
            using var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder { DataSource = databasePath, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString());
            connection.Open();
            Database.Execute(connection, "PRAGMA wal_checkpoint(TRUNCATE)");
        }
        catch (SqliteException)
        {
        }
    }

    /// <summary>La fenêtre qui se ferme garde la base ouverte un court instant.</summary>
    private static void MoveWhenFree(string from, string to, TimeSpan wait)
    {
        var deadline = Environment.TickCount64 + (long)wait.TotalMilliseconds;
        while (true)
        {
            try
            {
                File.Move(from, to);
                return;
            }
            catch (IOException) when (File.Exists(from) && Environment.TickCount64 < deadline)
            {
                Thread.Sleep(100);
            }
        }
    }

    private static void MoveIfAny(string from, string to)
    {
        if (File.Exists(from))
        {
            File.Move(from, to);
        }
    }
}
