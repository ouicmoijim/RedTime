using System.Buffers.Binary;
using System.Text;

namespace RedTime.Core.Apps;

/// <summary>Nom et type d'un titre Steam, même s'il n'est pas installé.</summary>
/// <param name="Type">« Game », « Application », « Tool »…, avec une casse variable.</param>
public sealed record SteamAppInfo(int AppId, string Name, string Type)
{
    private const uint Magic = 0x0756442A;
    private const int HeaderSize = 44;
    private const int EntrySize = 80;
    private const int HashSize = 20;

    /// <summary>
    /// Lit un fichier <c>appcache\appinfo\appinfo_*.vdf</c>. Ce format n'est pas documenté par Valve; il a
    /// été relevé et vérifié sur de vrais fichiers le 2026-12-28 : un en-tête, un index, une table de
    /// textes, puis une fiche par titre, précédée de son empreinte SHA-1.
    /// </summary>
    /// <returns>Ce qui a pu être lu. Un format inconnu ne donne rien.</returns>
    public static IReadOnlyList<SteamAppInfo> Read(ReadOnlySpan<byte> file)
    {
        var result = new List<SteamAppInfo>();
        if (file.Length < HeaderSize || Number(file, 0) != Magic)
        {
            return result;
        }

        var (count, indexSize, textSize) = (Number(file, 16), Number(file, 20), Number(file, 28));
        if (HeaderSize + (long)indexSize + textSize > file.Length)
        {
            return result;
        }

        var index = file.Slice(HeaderSize, (int)indexSize);
        var texts = Texts(file.Slice(HeaderSize + (int)indexSize, (int)textSize));
        var data = file[(HeaderSize + (int)indexSize + (int)textSize)..];
        long expected = 0;
        for (int i = 0, at = 0; i < count; i++, at += EntrySize)
        {
            // Une entrée de l'index est parfois un peu plus longue. Les fiches se suivent sans trou, ce qui
            // permet de retrouver le début de la suivante.
            while (at + 12 <= index.Length && Number(index, at + 4) != expected)
            {
                at++;
            }

            if (at + 12 > index.Length)
            {
                break;
            }

            var size = Number(index, at + 8);
            if (size < HashSize || expected + size > data.Length)
            {
                break;
            }

            if (ReadEntry(data.Slice((int)expected + HashSize, (int)size - HashSize), texts) is var (name, type) && name is not null)
            {
                result.Add(new SteamAppInfo((int)Number(index, at), name, type ?? string.Empty));
            }

            expected += size;
        }

        return result;
    }

    private static (string? Name, string? Type) ReadEntry(ReadOnlySpan<byte> entry, List<string> texts)
    {
        string? name = null, type = null;
        var depth = 0;
        var isCommon = false;
        for (var at = 0; at < entry.Length;)
        {
            var kind = entry[at++];
            if (kind == 8)
            {
                depth--;
                isCommon &= depth >= 2;
                continue;
            }

            if (at + 4 > entry.Length || Number(entry, at) >= texts.Count)
            {
                break;
            }

            var key = texts[(int)Number(entry, at)];
            at += 4;
            switch (kind)
            {
                case 0:
                    depth++;
                    isCommon |= depth == 2 && key == "common";
                    break;
                case 1:
                    var length = entry[at..].IndexOf((byte)0);
                    if (length < 0)
                    {
                        return (name, type);
                    }

                    if (isCommon && depth == 2 && (key is "name" or "type"))
                    {
                        var value = Encoding.UTF8.GetString(entry.Slice(at, length));
                        (name, type) = key == "name" ? (value, type) : (name, value);
                    }

                    at += length + 1;
                    break;
                case 7 or 10:
                    at += 8;
                    break;
                default:
                    at += 4;
                    break;
            }
        }

        return (name, type);
    }

    private static List<string> Texts(ReadOnlySpan<byte> table)
    {
        var result = new List<string>();
        while (!table.IsEmpty)
        {
            var end = table.IndexOf((byte)0);
            end = end < 0 ? table.Length : end;
            result.Add(Encoding.UTF8.GetString(table[..end]));
            table = table[Math.Min(end + 1, table.Length)..];
        }

        return result;
    }

    private static uint Number(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadUInt32LittleEndian(bytes[at..]);
}
