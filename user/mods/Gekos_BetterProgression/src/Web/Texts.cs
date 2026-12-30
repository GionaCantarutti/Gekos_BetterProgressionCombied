using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace GekosBetterProgression.Web;

/// <summary>
/// The names of options and everything else that's written on the settings page, from texts.json5. The dev mode can change them while the server runs
/// </summary>
public static partial class Texts
{
    public const string FILE = "texts.json5";
    private const string TITLES = "titles", TEXTS = "texts";

    private static readonly Lock saving = new();
    private static volatile Dictionary<string, string> titles = [];
    private static volatile Dictionary<string, string> texts = [];

    static Texts()
    {
        Use(Parse(ConfigLoader.ReadEmbedded(FILE)));
        if (ShippedFiles.Read(FILE) is not { } newer) return;
        try
        {
            //Changes made in dev mode are in use right away, without building the mod again. Anything that's missing there still comes from the DLL
            Use(Parse(newer));
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { }
    }

    public static IEnumerable<string> Ids => texts.Keys;

    public static string? TitleOf(string option) => titles.GetValueOrDefault(option);

    public static string Raw(string id) => texts.GetValueOrDefault(id, id);

    /// <summary>A text by its ID, with everything between { and } filled in</summary>
    public static string Of(string id, params (string name, object? value)[] args)
    {
        string text = Raw(id);
        return args.Length == 0 ? text : Blanks().Replace(text, blank => args.FirstOrDefault(arg => arg.name == blank.Groups[1].Value) is { name: not null } arg ? Convert.ToString(arg.value, System.Globalization.CultureInfo.InvariantCulture) ?? "" : blank.Value);
    }

    /// <summary>What the page fills in, such as "{count}"</summary>
    public static List<string> BlanksOf(string text) => Blanks().Matches(text).Select(blank => blank.Value).Distinct().ToList();

    public static void Save(string id, string text)
    {
        text = text.ReplaceLineEndings("\n").Trim();
        if (text.Length == 0) throw new ArgumentException("The text can't be empty");
        if (BlanksOf(text).Except(BlanksOf(Raw(id))).FirstOrDefault() is { } unknown) throw new ArgumentException($"The page doesn't know what {unknown} is");
        Change(TEXTS, id, text);
    }

    /// <param name="title">Null to go back to the name it has without this</param>
    public static void SaveTitle(string option, string? title) => Change(TITLES, option, title);

    private static void Change(string section, string name, string? value)
    {
        lock (saving)
        {
            string file = ShippedFiles.Read(FILE) ?? throw new InvalidOperationException("This build of the mod has no dev mode");
            var before = Parse(file);
            var after = (JsonObject)before.DeepClone();
            if (value is null) after[section]!.AsObject().Remove(name);
            else after[section]![name] = value;

            string changed = JsonText.Change(file, before, after, _ => null);
            if (!JsonNode.DeepEquals(Parse(changed), after)) throw new InvalidOperationException($"{FILE} couldn't be changed, nothing was saved");
            ShippedFiles.Write(FILE, changed);
            if (value is null) titles = titles.Where(title => title.Key != name).ToDictionary();
            Use(after);
        }
    }

    private static void Use(JsonObject file)
    {
        titles = With(titles, file[TITLES]);
        texts = With(texts, file[TEXTS]);
    }

    private static Dictionary<string, string> With(Dictionary<string, string> known, JsonNode? added)
    {
        var result = new Dictionary<string, string>(known);
        foreach (var (name, text) in added?.AsObject() ?? []) result[name] = text!.GetValue<string>();
        return result;
    }

    private static JsonObject Parse(string text) => JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!.AsObject();

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Blanks();
}
