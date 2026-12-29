using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using RedTime.Core.Apps;

namespace RedTime.Platform.Storage;

/// <summary>Mots écrits dans un fichier CSV, dans la langue de l'utilisateur.</summary>
/// <param name="Columns">App, type, émulateur, début, fin, heures ouvertes, heures actives, origine.</param>
public sealed record ExportWords(
    IReadOnlyList<string> Columns, string Game, string Software, string Emulator, string Measured, string Added, string Steam);

/// <summary>Écrit tout l'historique des apps suivies dans un fichier que d'autres programmes savent lire.</summary>
public sealed class Exporter(SqliteConnection connection, TimeZoneInfo zone)
{
    private const string Moment = "yyyy-MM-dd HH:mm:ss";

    // Une session en cours s'arrête à son dernier battement.
    private const string Lines = """
        SELECT a.id, a.name, a.kind, h.name AS host, 'measured' AS source, s.start_utc AS first,
               coalesce(s.end_utc, s.last_seen_utc) AS last, NULL AS date_from, NULL AS date_to,
               coalesce(s.end_utc, s.last_seen_utc) - s.start_utc AS open,
               (SELECT coalesce(sum(coalesce(p.end_utc, s.last_seen_utc) - p.start_utc), 0)
                FROM active_spans p WHERE p.session_id = s.id) AS active
        FROM sessions s
        JOIN apps a ON a.id = s.app_id AND a.status = 'tracked'
        LEFT JOIN apps h ON h.id = s.host_app_id
        UNION ALL
        SELECT a.id, a.name, a.kind, NULL, m.source, m.start_utc, m.start_utc + m.seconds, m.date_from, m.date_to, m.seconds, m.seconds
        FROM manual_entries m
        JOIN apps a ON a.id = m.app_id AND a.status = 'tracked'
        ORDER BY 6, 8, 2
        """;

    /// <param name="culture">Séparateur et virgule décimale attendus par le tableur de l'utilisateur.</param>
    public void WriteCsv(Stream stream, ExportWords words, CultureInfo culture)
    {
        // Avec la marque d'ordre des octets, sans laquelle Excel lit mal les accents.
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), leaveOpen: true) { NewLine = "\r\n" };
        var separator = culture.TextInfo.ListSeparator;
        Write(words.Columns);
        foreach (var line in Read())
        {
            Write(
            [
                line.App,
                line.Kind switch { AppKind.Game => words.Game, AppKind.Software => words.Software, _ => words.Emulator },
                line.Host ?? string.Empty,
                line.Start,
                line.End,
                Hours(line.Open),
                Hours(line.Active),
                line.Source switch { "manual" => words.Added, "steam" => words.Steam, _ => words.Measured },
            ]);
        }

        void Write(IReadOnlyList<string> cells) => writer.WriteLine(string.Join(separator, cells.Select(c => Escape(c, separator))));

        string Hours(long seconds) => (seconds / 3600.0).ToString("0.####", culture);
    }

    public void WriteJson(Stream stream)
    {
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        writer.WriteString("exported", TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone));
        writer.WriteStartArray("groups");
        foreach (var group in new GroupStore(connection).All())
        {
            writer.WriteStartObject();
            writer.WriteString("name", group.Name);
            writer.WriteStartArray("apps");
            foreach (var id in group.AppIds)
            {
                writer.WriteNumberValue(id);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("entries");
        foreach (var line in Read())
        {
            writer.WriteStartObject();
            writer.WriteNumber("appId", line.AppId);
            writer.WriteString("app", line.App);
            writer.WriteString("kind", AppCatalog.ToText(line.Kind));
            writer.WriteString("source", line.Source);
            WriteIfAny("emulator", line.Host);
            WriteIfAny("start", line.Start);
            WriteIfAny("end", line.End);
            writer.WriteNumber("openSeconds", line.Open);
            writer.WriteNumber("activeSeconds", line.Active);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();

        void WriteIfAny(string name, string? value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                writer.WriteString(name, value);
            }
        }
    }

    /// <summary>
    /// Un nom qui commence par « = » serait exécuté par un tableur comme une formule : l'apostrophe en fait du texte.
    /// </summary>
    private static string Escape(string cell, string separator)
    {
        if (cell.Length > 0 && cell[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            cell = $"'{cell}";
        }

        return cell.Contains(separator, StringComparison.Ordinal) || cell.AsSpan().ContainsAny("\"\r\n")
            ? $"\"{cell.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : cell;
    }

    private IEnumerable<Line> Read()
    {
        using var command = connection.CreateCommand();
        command.CommandText = Lines;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            yield return new Line(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2) switch { "game" => AppKind.Game, "software" => AppKind.Software, _ => AppKind.Emulator },
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetString(4),
                When(5, 7),
                When(6, 8),
                reader.GetInt64(9),
                reader.GetInt64(10));
        }

        // Un moment précis, sinon une date seule, sinon rien.
        string When(int moment, int date) =>
            !reader.IsDBNull(moment)
                ? TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(moment)), zone).ToString(Moment, CultureInfo.InvariantCulture)
                : reader.IsDBNull(date) ? string.Empty : reader.GetString(date);
    }

    private sealed record Line(
        long AppId, string App, AppKind Kind, string? Host, string Source, string Start, string End, long Open, long Active);
}
