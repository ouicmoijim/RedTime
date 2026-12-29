using Microsoft.Data.Sqlite;

namespace RedTime.Platform.Storage;

/// <summary>Accès à la base SQLite de RedTime, réglé pour consommer peu.</summary>
public static class Database
{
    /// <summary>Ouvre la base, la crée au besoin et la met au schéma courant.</summary>
    public static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            ForeignKeys = true,
            // Une seule connexion par programme : une réserve de connexions ne servirait à rien.
            Pooling = false,
            DefaultTimeout = 5,
        }.ToString());

        try
        {
            connection.Open();

            // WAL : la fenêtre peut lire pendant que l'agent écrit.
            // synchronous=NORMAL : pas d'écriture forcée sur le disque à chaque enregistrement, et sans
            // risque de corruption. Une panne de courant peut seulement perdre les dernières secondes.
            // cache_size : 512 Kio au lieu de 2 Mio.
            Execute(connection, """
                PRAGMA journal_mode = WAL;
                PRAGMA synchronous = NORMAL;
                PRAGMA cache_size = -512;
                PRAGMA journal_size_limit = 1048576;
                """);

            if (Migrator.VersionToKeep(connection) is { } version)
            {
                Backups.MakeBeforeUpdate(connection, path, version);
            }

            Migrator.Apply(connection, Migrator.Embedded);
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>Pour lire un réglage sans rien changer, quel que soit le schéma.</summary>
    public static SqliteConnection OpenReadOnly(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    internal static void Execute(SqliteConnection connection, string sql, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
#pragma warning disable CA2100 // Toujours du SQL écrit dans RedTime, jamais une saisie.
        command.CommandText = sql;
#pragma warning restore CA2100
        command.ExecuteNonQuery();
    }
}
