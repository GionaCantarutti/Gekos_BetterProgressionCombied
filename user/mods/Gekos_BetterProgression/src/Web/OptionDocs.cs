namespace GekosBetterProgression.Web;

/// <summary>
/// Reads the comments of config.json5, so that they only have to be written once and also show up as tooltips in the settings page.
/// A comment belongs to the option right below it, or to the one on the same line
/// </summary>
public static class OptionDocs
{
    public static Dictionary<string, string> Read(string text)
    {
        var docs = new Dictionary<string, List<string>>();
        var above = new List<string>();
        var sections = new Stack<(string path, bool isObject)>();
        string path = "";
        string? onThisLine = null;
        bool emptyLine = true;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];

            if (c == '\n')
            {
                //An empty line separates a comment from whatever comes next
                if (emptyLine) above.Clear();
                emptyLine = true;
                onThisLine = null;
                continue;
            }
            if (char.IsWhiteSpace(c)) continue;
            emptyLine = false;

            if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                int end = text.IndexOf('\n', i);
                if (end < 0) end = text.Length;
                string comment = text[i..end].TrimStart('/').Trim();

                if (onThisLine is not null) Add(docs, onThisLine, [comment]);
                else above.Add(comment);

                i = end - 1;
            }
            else if (c == '"')
            {
                int end = i + 1;
                while (text[end] != '"') end += text[end] == '\\' ? 2 : 1;
                string value = text[(i + 1)..end];
                i = end;

                int next = end + 1;
                while (next < text.Length && char.IsWhiteSpace(text[next])) next++;
                bool isOption = sections.Count > 0 && sections.Peek().isObject && next < text.Length && text[next] == ':';
                if (!isOption) continue;

                path = sections.Peek().path.Length == 0 ? value : $"{sections.Peek().path}.{value}";
                onThisLine = path;
                if (above.Count > 0) Add(docs, path, above);
                above.Clear();
            }
            else if (c is '{' or '[')
            {
                sections.Push((sections.Count == 0 ? "" : path, c == '{'));
                above.Clear();
            }
            else if (c is '}' or ']')
            {
                path = sections.Pop().path;
                above.Clear();
            }
        }

        return docs.ToDictionary(doc => doc.Key, doc => string.Join("\n", doc.Value));
    }

    private static void Add(Dictionary<string, List<string>> docs, string path, List<string> lines)
    {
        if (!docs.TryGetValue(path, out var known)) docs[path] = known = [];
        known.AddRange(lines);
    }
}
