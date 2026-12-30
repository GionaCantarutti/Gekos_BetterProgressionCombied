namespace GekosBetterProgression.Web;

/// <summary>
/// Reads the comments of config.json5, so that they only have to be written once and also show up as tooltips in the settings page.
/// A comment belongs to the option right below it, or to the one on the same line
/// </summary>
public static class OptionDocs
{
    public static Dictionary<string, string> Read(string text) => Read(text, [], []);

    private static Dictionary<string, string> Read(string text, Dictionary<string, int> positions, Dictionary<string, (int start, int end)> inline)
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

                if (onThisLine is not null)
                {
                    Add(docs, onThisLine, [comment]);
                    inline.TryAdd(onThisLine, (i, end));
                }
                else above.Add(comment);

                i = end - 1;
            }
            else if (c == '"')
            {
                int start = i;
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
                positions.TryAdd(path, start);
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

    /// <summary>Changes the comment of an option and nothing else</summary>
    public static string Write(string text, string path, string doc)
    {
        var positions = new Dictionary<string, int>();
        var inline = new Dictionary<string, (int start, int end)>();
        Read(text, positions, inline);
        if (!positions.TryGetValue(path, out int option)) throw new InvalidOperationException($"{path} isn't in {ConfigLoader.MAIN_FILE}");

        int line = LineStart(text, option);
        string indent = text[line..option];
        if (!string.IsNullOrWhiteSpace(indent)) throw new InvalidOperationException($"{path} isn't on a line of its own in {ConfigLoader.MAIN_FILE}");

        int start = line;
        while (start > 0 && text[LineStart(text, start - 1)..start].TrimStart().StartsWith("//")) start = LineStart(text, start - 1);

        var lines = doc.ReplaceLineEndings("\n").Trim().Split('\n').Select(one => one.Trim().TrimStart('/').Trim()).ToList();
        if (lines is [""]) lines.Clear();
        string wanted = string.Join("\n", lines);

        string changed = text;
        if (inline.TryGetValue(path, out var beside))
        {
            //What's on the same line stays there if it wasn't changed
            if (lines.Count > 0 && lines[^1] == text[beside.start..beside.end].TrimStart('/').Trim()) lines.RemoveAt(lines.Count - 1);
            else changed = text[..beside.start].TrimEnd(' ') + text[beside.end..];
        }
        changed = changed[..start] + string.Concat(lines.Select(one => $"{indent}//{one}\n")) + changed[line..];

        if (Read(changed).GetValueOrDefault(path, "") != wanted) throw new InvalidOperationException($"The comment of {path} couldn't be changed, nothing was saved");
        return changed;
    }

    private static int LineStart(string text, int from) => from == 0 ? 0 : text.LastIndexOf('\n', from - 1) + 1;

    private static void Add(Dictionary<string, List<string>> docs, string path, List<string> lines)
    {
        if (!docs.TryGetValue(path, out var known)) docs[path] = known = [];
        known.AddRange(lines);
    }
}
