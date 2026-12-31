using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;

namespace Posyra.Chatlet.Proof;

internal static class PackageChecks
{
    public const string ModId = "posyra.chatlet";

    public static void Run(string zip, string version, Action<bool, string> check)
    {
        using var archive = ZipFile.OpenRead(zip);
        using var manifest = JsonDocument.Parse(archive.GetEntry("mod.json")!.Open());
        var root = manifest.RootElement;
        var entry = root.GetProperty("entry");
        var dependencies = entry.GetProperty("dependencies").EnumerateArray().ToArray();
        var api = dependencies.Single(d => !d.GetProperty("isOptional").GetBoolean());
        check(api.GetProperty("id").GetString() == "everywhere.api" &&
            api.GetProperty("version").GetString() == "[1.2.0,2.0.0-0)" &&
            api.GetProperty("assemblies").EnumerateArray().Single().GetString() == "Everywhere.Mods.Api" &&
            entry.GetProperty("hostVersion").GetString() == "[1.0.0-canary.20261231.46,2.0.0)",
            "the package requires Canary 46 and the built-in Everywhere API 1.2 sidebar contract");
        check(root.GetProperty("id").GetString() == ModId && root.GetProperty("version").GetString() == version &&
            entry.GetProperty("$type").GetString() == "universal" && entry.GetProperty("type").GetString() == typeof(ChatletMod).FullName,
            "published identity and universal entry point match this build");
        var optional = dependencies.Where(d => d.GetProperty("isOptional").GetBoolean()).ToArray();
        check(optional.Length == 2 && optional.All(item => item.GetProperty("isOptional").GetBoolean() &&
            item.GetProperty("assemblies").GetArrayLength() == 0) && optional.Select(d => d.GetProperty("id").GetString()).Order()
            .SequenceEqual(["posyra.context-insight", "posyra.framelet"]), "optional companions do not load assemblies across contexts");
        foreach (var lang in new[] { "en", "zh-hans" })
            check(!string.IsNullOrWhiteSpace(root.GetProperty("description").GetProperty(lang).GetString()) &&
                archive.GetEntry(root.GetProperty("readme").GetProperty(lang).GetString()!) is { Length: > 0 }, "localized metadata and guide " + lang);
        var icon = archive.GetEntry("Assets/Icon.svg")!;
        using var stream = icon.Open();
        check(icon.Length <= 32768 && XDocument.Load(stream).Root?.Attribute("viewBox")?.Value == "0 0 64 64", "external icon is small and vector-based");
        check(archive.Entries.Where(item => item.FullName.EndsWith(".dll", StringComparison.Ordinal)).Select(e => e.FullName)
            .Order().SequenceEqual(["Chatlet.dll", "zh-Hans/Chatlet.resources.dll"]), "no platform DLL or private runtime dependency");
    }
}
