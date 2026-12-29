using System.Globalization;
using Microsoft.Data.Sqlite;

namespace RedTime.Platform.Storage;

internal sealed record Migration(int Version, string Sql);

/// <summary>Applique les migrations manquantes. La version du schéma est dans <c>PRAGMA user_version</c>.</summary>
internal static class Migrator
{
    // Fichiers Storage/Migrations/NNNN_nom.sql. Ne jamais modifier une migration déjà publiée.
    public static IReadOnlyList<Migration> Embedded { get; } = LoadEmbedded();

    public static void Apply(SqliteConnection connection, IReadOnlyList<Migration> migrations)
    {
        var latest = migrations[^1].Version;
        if (ReadVersion(connection, null) == latest)
        {
            return;
        }

        // Transaction immédiate : si l'agent et la fenêtre démarrent ensemble, un seul migre à la fois.
        using var transaction = connection.BeginTransaction(deferred: false);
        var current = ReadVersion(connection, transaction);
        if (current > latest)
        {
            throw new InvalidOperationException(
                $"La base de données vient d'une version plus récente de RedTime (schéma {current}, attendu {latest}).");
        }

        foreach (var migration in migrations.Where(m => m.Version > current))
        {
            Database.Execute(connection, migration.Sql, transaction);
            Database.Execute(
                connection,
                string.Create(CultureInfo.InvariantCulture, $"PRAGMA user_version = {migration.Version}"),
                transaction);
        }

        transaction.Commit();
    }

    /// <returns>La version de la base si elle contient déjà des données et doit changer, sinon <c>null</c>.</returns>
    public static int? VersionToKeep(SqliteConnection connection) =>
        ReadVersion(connection, null) is > 0 and var version && version < Embedded[^1].Version ? version : null;

    private static int ReadVersion(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static Migration[] LoadEmbedded()
    {
        var assembly = typeof(Migrator).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(name => name.EndsWith(".sql", StringComparison.Ordinal))
            .Select(name =>
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
                return new Migration(int.Parse(name.AsSpan(0, 4), CultureInfo.InvariantCulture), reader.ReadToEnd());
            })
            .OrderBy(m => m.Version)
            .ToArray();
    }
}
