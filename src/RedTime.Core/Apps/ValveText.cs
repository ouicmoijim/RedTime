using System.Text;

namespace RedTime.Core.Apps;

/// <summary>
/// Format texte de Valve : des chaînes entre guillemets et des blocs entre accolades. La lecture est
/// tolérante : un fichier coupé ou un bloc inattendu donne ce qui a pu être lu, jamais une erreur.
/// </summary>
public sealed class ValveNode
{
    private readonly Dictionary<string, ValveNode> _children = new(StringComparer.OrdinalIgnoreCase);

    public string? Value { get; private init; }

    public IReadOnlyDictionary<string, ValveNode> Children => _children;

    /// <returns>Le bloc ou la valeur au bout du chemin, ou <c>null</c>.</returns>
    public ValveNode? Find(params ReadOnlySpan<string> path)
    {
        var node = this;
        foreach (var name in path)
        {
            if (!node._children.TryGetValue(name, out node))
            {
                return null;
            }
        }

        return node;
    }

    public static ValveNode Parse(string text)
    {
        var root = new ValveNode();
        var open = new Stack<ValveNode>([root]);
        string? key = null;
        for (var i = 0; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '{':
                    var block = new ValveNode();
                    open.Peek()._children[key ?? string.Empty] = block;
                    open.Push(block);
                    key = null;
                    break;
                case '}':
                    key = null;
                    if (open.Count > 1)
                    {
                        open.Pop();
                    }

                    break;
                case '"':
                    var value = ReadString(text, ref i);
                    if (key is null)
                    {
                        key = value;
                    }
                    else
                    {
                        open.Peek()._children[key] = new ValveNode { Value = value };
                        key = null;
                    }

                    break;
            }
        }

        return root;
    }

    // i pointe sur le guillemet ouvrant, puis sur le fermant au retour.
    private static string ReadString(string text, ref int i)
    {
        var result = new StringBuilder();
        for (i++; i < text.Length && text[i] != '"'; i++)
        {
            if (text[i] == '\\' && i + 1 < text.Length)
            {
                i++;
            }

            result.Append(text[i]);
        }

        return result.ToString();
    }
}
