using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GekosBetterProgression;

/// <summary>
/// Changes values inside of the text of a JSON5 file and leaves everything else the way it was written, comments and formatting included.
/// Entries that get removed take their comments with them. New IDs get a comment with their name, and so do the ones that replace another one that had it
/// </summary>
public class JsonText
{
    private const int INDENT = 4;
    private static readonly JsonSerializerOptions RELAXED = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    //Start and End are around the value. For sections and lists that includes the brackets
    private record Node(int Start, int End, char Kind, List<Entry> Entries);
    private record Entry(string? Name, int Start, Node Value, int Comma);

    private readonly string text;
    private readonly Func<string, string?> nameOf;
    private readonly List<(int start, int end, string text)> edits = [];
    private int position;

    private JsonText(string text, Func<string, string?> nameOf)
    {
        this.text = text;
        this.nameOf = nameOf;
    }

    /// <param name="before">What the text says now</param>
    /// <param name="after">What it should say</param>
    /// <param name="nameOf">The name of an ID, or null if it isn't one</param>
    public static string Change(string text, JsonObject before, JsonObject after, Func<string, string?> nameOf)
    {
        var json = new JsonText(text, nameOf);
        json.ChangeValue(json.ReadValue(), before, after);

        var result = new StringBuilder();
        int done = 0;
        foreach (var (start, end, replacement) in json.edits.OrderBy(edit => edit.start).ThenBy(edit => edit.end))
        {
            result.Append(text, done, start - done).Append(replacement);
            done = end;
        }
        return result.Append(text, done, text.Length - done).ToString();
    }

    // ---------------------------------------------
    // READING
    // ---------------------------------------------

    private void SkipSpace()
    {
        while (position < text.Length)
        {
            if (char.IsWhiteSpace(text[position])) position++;
            else if (At("//")) position = LineEnd(position);
            else if (At("/*")) position = text.IndexOf("*/", position, StringComparison.Ordinal) + 2;
            else return;
        }
    }

    private bool At(string expected) => string.CompareOrdinal(text, position, expected, 0, expected.Length) == 0;

    private Node ReadValue()
    {
        SkipSpace();
        int start = position;
        char first = text[position];

        if (first is '{' or '[')
        {
            position++;
            var entries = new List<Entry>();
            for (SkipSpace(); text[position] is not ('}' or ']'); SkipSpace()) entries.Add(ReadEntry(first == '{'));
            position++;
            return new Node(start, position, first, entries);
        }

        if (first == '"') SkipString();
        else while (position < text.Length && !char.IsWhiteSpace(text[position]) && text[position] is not (',' or '}' or ']' or '/')) position++;
        return new Node(start, position, 'v', []);
    }

    private Entry ReadEntry(bool hasName)
    {
        int start = position;
        string? name = null;
        if (hasName)
        {
            SkipString();
            name = JsonSerializer.Deserialize<string>(text[start..position]);
            SkipSpace();
            position++; //The colon
        }
        var value = ReadValue();
        SkipSpace();
        int comma = -1;
        if (text[position] == ',') comma = position++;
        return new Entry(name, start, value, comma);
    }

    private void SkipString()
    {
        for (position++; text[position] != '"'; position++) if (text[position] == '\\') position++;
        position++;
    }

    private int LineEnd(int from)
    {
        int end = text.IndexOf('\n', from);
        if (end < 0) end = text.Length;
        return end > from && text[end - 1] == '\r' ? end - 1 : end;
    }

    private int LineStart(int from) => from == 0 ? 0 : text.LastIndexOf('\n', from - 1) + 1;

    private string IndentAt(int from)
    {
        int start = LineStart(from), end = start;
        while (end < text.Length && text[end] is ' ' or '\t') end++;
        return text[start..end];
    }

    // ---------------------------------------------
    // CHANGING
    // ---------------------------------------------

    private void Edit(int start, int end, string replacement) => edits.Add((start, end, replacement));

    private void ChangeValue(Node node, JsonNode? before, JsonNode? after)
    {
        if (JsonNode.DeepEquals(before, after)) return;

        if (node.Kind == '{' && before is JsonObject oldSection && after is JsonObject newSection)
        {
            ChangeSection(node, oldSection, newSection);
        }
        else if (node.Kind == '[' && before is JsonArray oldList && after is JsonArray newList && !IsNumbers(newList))
        {
            ChangeList(node, oldList, newList);
        }
        else
        {
            Edit(node.Start, node.End, Write(after, IndentAt(node.Start)));
        }
    }

    private void ChangeSection(Node node, JsonObject before, JsonObject after)
    {
        var kept = new bool[node.Entries.Count];
        for (int i = 0; i < kept.Length; i++)
        {
            var entry = node.Entries[i];
            kept[i] = after.ContainsKey(entry.Name!);
            //If something is there twice then the last one counts
            bool counts = node.Entries.FindLastIndex(other => other.Name == entry.Name) == i;
            if (kept[i] && counts) ChangeEntry(entry, before[entry.Name!], after[entry.Name!]);
        }

        var added = after.Where(option => !before.ContainsKey(option.Key)).Select(option => (kept.Length - 1, (string?)option.Key, option.Value)).ToList();
        Rearrange(node, kept, added);
    }

    private void ChangeList(Node node, JsonArray before, JsonArray after)
    {
        var kept = new bool[before.Count];
        var added = new List<(int, string?, JsonNode?)>();
        int i = 0, j = 0;

        foreach (var (nextOld, nextNew) in InCommon(before, after).Append((before.Count, after.Count)))
        {
            //What's between two entries that stayed the same was either edited, removed or added
            for (; i < nextOld && j < nextNew; i++, j++)
            {
                kept[i] = true;
                ChangeEntry(node.Entries[i], before[i], after[j]);
            }
            i = nextOld;
            for (; j < nextNew; j++) added.Add((nextOld - 1, null, after[j]));

            if (nextOld < before.Count) kept[nextOld] = true;
            i++;
            j++;
        }

        Rearrange(node, kept, added);
    }

    //The longest series of entries that are in both lists in the same order
    private static List<(int, int)> InCommon(JsonArray before, JsonArray after)
    {
        var length = new int[before.Count + 1, after.Count + 1];
        for (int i = before.Count - 1; i >= 0; i--)
        {
            for (int j = after.Count - 1; j >= 0; j--)
            {
                length[i, j] = JsonNode.DeepEquals(before[i], after[j]) ? length[i + 1, j + 1] + 1 : Math.Max(length[i + 1, j], length[i, j + 1]);
            }
        }

        var result = new List<(int, int)>();
        for (int i = 0, j = 0; i < before.Count && j < after.Count;)
        {
            if (JsonNode.DeepEquals(before[i], after[j])) result.Add((i++, j++));
            else if (length[i + 1, j] >= length[i, j + 1]) i++;
            else j++;
        }
        return result;
    }

    private void ChangeEntry(Entry entry, JsonNode? before, JsonNode? after)
    {
        ChangeValue(entry.Value, before, after);

        //A comment with the name of the previous ID would be wrong now
        if (CommentAfter(entry) is not { } comment || !IsText(before, out string oldId) || !IsText(after, out string newId) || oldId == newId) return;
        if (nameOf(oldId) is not null && nameOf(newId) is { } name) Edit(comment, LineEnd(comment), $"//{name}");
    }

    private static bool IsText(JsonNode? node, out string value)
    {
        value = "";
        return node is JsonValue text && text.TryGetValue(out value!);
    }

    //Where the comment on the same line starts, if nothing else comes before it
    private int? CommentAfter(Entry entry)
    {
        int at = EndOf(entry);
        while (at < text.Length && text[at] is ' ' or '\t') at++;
        return at + 1 < text.Length && text[at] == '/' && text[at + 1] == '/' ? at : null;
    }

    private static int EndOf(Entry entry) => entry.Comma >= 0 ? entry.Comma + 1 : entry.Value.End;

    private bool HasOwnLines(Entry entry)
    {
        return string.IsNullOrWhiteSpace(text[LineStart(entry.Start)..entry.Start])
            && (CommentAfter(entry) is not null || string.IsNullOrWhiteSpace(text[EndOf(entry)..LineEnd(EndOf(entry))]));
    }

    //Takes out the entries that aren't kept, and adds new ones after the entries with the given indexes
    private void Rearrange(Node node, bool[] kept, List<(int after, string? name, JsonNode? value)> added)
    {
        if (added.Count == 0 && kept.All(keep => keep)) return;

        var entries = node.Entries;
        bool onLines = entries.Count == 0 || entries.All(HasOwnLines);
        string outer = IndentAt(node.Start);
        string inner = entries.Count > 0 && onLines ? IndentAt(entries[0].Start) : outer + new string(' ', INDENT);

        if (entries.Count == 0 && string.IsNullOrWhiteSpace(text[(node.Start + 1)..(node.End - 1)]) || !onLines && !kept.Contains(true))
        {
            string lines = string.Join("\n", added.Select((entry, i) => WriteLine(entry.name, entry.value, inner, i < added.Count - 1)));
            string close = node.Kind == '{' ? "}" : "]";
            Edit(node.Start, node.End, added.Count == 0 ? text[node.Start] + close : $"{text[node.Start]}\n{lines}\n{outer}{close}");
            return;
        }

        bool endsWithComma = entries.Count > 0 && entries[^1].Comma >= 0;
        int lastKept = Array.LastIndexOf(kept, true);

        for (int i = 0; i < entries.Count; i++)
        {
            if (!kept[i]) Remove(entries, i, lastKept, onLines);
        }

        //New entries go after the closest entry that's still there
        var places = added.GroupBy(entry => entry.after < 0 ? -1 : Array.FindLastIndex(kept, entry.after, keep => keep)).ToList();
        int lastPlace = places.Count > 0 ? places.Max(place => place.Key) : -1;
        bool addsLast = places.Count > 0 && lastPlace == lastKept;

        //Goes first, the new entries can end up in the same place
        if (onLines && lastKept >= 0)
        {
            var last = entries[lastKept];
            if (addsLast && last.Comma < 0) Edit(last.Value.End, last.Value.End, ",");
            else if (!addsLast && last.Comma >= 0 && !endsWithComma) Edit(last.Comma, last.Comma + 1, "");
        }

        foreach (var place in places)
        {
            var group = place.ToList();
            if (!onLines)
            {
                string values = string.Join(", ", group.Select(entry => Named(entry.name) + Write(entry.value, outer)));
                if (place.Key >= 0) Edit(entries[place.Key].Value.End, entries[place.Key].Value.End, ", " + values);
                else Edit(node.Start + 1, node.Start + 1, values + ", ");
                continue;
            }

            int at = LineEnd(place.Key >= 0 ? EndOf(entries[place.Key]) : node.Start);
            for (int i = 0; i < group.Count; i++)
            {
                bool isLast = place.Key == lastKept && i == group.Count - 1;
                Edit(at, at, "\n" + WriteLine(group[i].name, group[i].value, inner, !isLast || endsWithComma));
            }
        }

    }

    private void Remove(List<Entry> entries, int index, int lastKept, bool onLines)
    {
        var entry = entries[index];
        if (!onLines)
        {
            //Together with the comma before it if nothing comes after, otherwise with the one after it
            if (index > lastKept) Edit(entries[index - 1].Value.End, index == entries.Count - 1 ? EndOf(entry) : entry.Value.End, "");
            else Edit(entry.Start, entries[index + 1].Start, "");
            return;
        }

        int start = LineStart(entry.Start);
        while (start > 0 && text[LineStart(start - 1)..start].TrimStart().StartsWith("//")) start = LineStart(start - 1);
        int end = text.IndexOf('\n', EndOf(entry));
        Edit(start, end < 0 ? text.Length : end + 1, "");
    }

    // ---------------------------------------------
    // WRITING
    // ---------------------------------------------

    private static bool IsNumbers(JsonArray list) => list.Count > 0 && list.All(entry => entry is JsonArray inner ? IsNumbers(inner) : entry?.GetValueKind() == JsonValueKind.Number);

    private static string Named(string? name) => name is null ? "" : JsonSerializer.Serialize(name, RELAXED) + ": ";

    private string WriteLine(string? name, JsonNode? value, string indent, bool comma)
    {
        string line = indent + Named(name) + Write(value, indent) + (comma ? "," : "");
        string id = name ?? (IsText(value, out string text) ? text : "");
        return !line.Contains('\n') && nameOf(id) is { } known ? $"{line} //{known}" : line;
    }

    private string Write(JsonNode? value, string indent)
    {
        string inner = indent + new string(' ', INDENT);
        switch (value)
        {
            case JsonArray { Count: 0 }: return "[]";
            case JsonObject { Count: 0 }: return "{}";
            case JsonArray list when IsNumbers(list):
                return $"[{string.Join(", ", list.Select(entry => entry!.ToJsonString()))}]";
            case JsonArray list:
                return $"[\n{string.Join("\n", list.Select((entry, i) => WriteLine(null, entry, inner, i < list.Count - 1)))}\n{indent}]";
            case JsonObject section:
                return $"{{\n{string.Join("\n", section.Select((option, i) => WriteLine(option.Key, option.Value, inner, i < section.Count - 1)))}\n{indent}}}";
            default:
                return value?.ToJsonString(RELAXED) ?? "null";
        }
    }
}
