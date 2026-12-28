using System.Text;

namespace RedTime.Core.Apps;

public static class AppName
{
    /// <summary>Retire les symboles de marque et les espaces en trop.</summary>
    public static string Clean(string name)
    {
        var result = new StringBuilder(name.Length);
        foreach (var c in name)
        {
            if (c is '™' or '®' or '©')
            {
                continue;
            }

            if (!char.IsWhiteSpace(c))
            {
                result.Append(c);
            }
            else if (result.Length > 0 && result[^1] != ' ')
            {
                result.Append(' ');
            }
        }

        return result.ToString().TrimEnd();
    }
}
