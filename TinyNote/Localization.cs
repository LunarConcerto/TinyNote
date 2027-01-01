global using static TinyNote.Localization;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TinyNote;

static class Localization
{
    const string English = "en-US";
    const string Prefix = "Languages.";
    static readonly Dictionary<string, Dictionary<string, string>> packs = new(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, string> fallback;
    static Dictionary<string, string> current;
    internal static string Folder { get; private set; } = "";
    internal static string Choice { get; private set; } = "";
    internal static IEnumerable<string> Codes => packs.Keys.OrderBy(c => c);
    internal static string LanguageName(string code) => code == "" ? Tr("language.auto") : packs[code]["_name"];

    static Localization()
    {
        var assembly = typeof(Localization).Assembly;
        foreach (var key in assembly.GetManifestResourceNames().Where(k => k.StartsWith(Prefix) && k.EndsWith(".json")))
        {
            using var stream = assembly.GetManifestResourceStream(key)!;
            packs[key[Prefix.Length..^5]] = Read(stream);
        }
        current = fallback = packs[English];
        SelectLanguage("");
    }

    static Dictionary<string, string> Read(Stream stream) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? throw new JsonException();

    internal static void InitializeLanguages(string root, Store store)
    {
        Folder = Path.Combine(root, "Languages");
        try
        {
            if (Directory.Exists(Folder))
                foreach (var path in Directory.EnumerateFiles(Folder, "*.json"))
                {
                    var code = Path.GetFileNameWithoutExtension(path);
                    if (!Regex.IsMatch(code, @"^[a-zA-Z]{2,3}(-[a-zA-Z0-9]{2,8})*$")) continue;
                    try
                    {
                        using var file = File.OpenRead(path);
                        if (file.Length > 1024 * 1024) continue;
                        var pack = Read(file);
                        if (string.IsNullOrWhiteSpace(pack.GetValueOrDefault("_name"))) continue;
                        var merged = new Dictionary<string, string>(packs.GetValueOrDefault(code) ?? fallback);
                        foreach (var (key, value) in pack)
                            if (fallback.TryGetValue(key, out var original) && ValidTranslation(original, value)
                                && (key != "tray.tip" || value.Length <= 127))
                                merged[key] = value;
                        packs[code] = merged;
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
                    { System.Diagnostics.Trace.WriteLine(e); }
                }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { System.Diagnostics.Trace.WriteLine(e); }
        SelectLanguage(store.Load<string>("language").FirstOrDefault() ?? "");
    }

    static bool ValidTranslation(string original, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        static string[] Tokens(string s) => Regex.Matches(s, @"\{[0-9]+\}|[{}]").Select(m => m.Value).Order().ToArray();
        return Tokens(original).SequenceEqual(Tokens(value));
    }

    internal static void SelectLanguage(string code)
    {
        Choice = packs.ContainsKey(code) ? code : "";
        var culture = CultureInfo.CurrentUICulture;
        string? resolved = Choice != "" ? Choice : Codes.FirstOrDefault(c =>
            c.Equals(culture.Name, StringComparison.OrdinalIgnoreCase));
        if (resolved == null && culture.TwoLetterISOLanguageName == "zh") resolved = "zh-CN";
        resolved ??= Codes.FirstOrDefault(c => c.Split('-')[0] == culture.TwoLetterISOLanguageName);
        current = packs[resolved ?? English];
    }

    internal static string Tr(string key) => current.GetValueOrDefault(key) ?? fallback.GetValueOrDefault(key) ?? key;
    internal static string Tr(string key, params object[] values) => string.Format(CultureInfo.CurrentCulture, Tr(key), values);
}
