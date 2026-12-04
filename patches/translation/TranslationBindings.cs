using System.Reflection;
using System.Text.Json;

namespace Recompiled.Translation;

internal sealed record ScriptBinding(string Overlay, string Kind, uint Address, byte[] Original);

internal static class TranslationBindings
{
    private const string ResourceName = ".translation.translation_bindings.json";

    internal static readonly JsonElement Root = Load();

    private static JsonElement Load()
    {
        var asm = Assembly.GetExecutingAssembly();
        var name = Array.Find(asm.GetManifestResourceNames(), n => n.EndsWith(ResourceName, StringComparison.OrdinalIgnoreCase))?? throw new FileNotFoundException();
        using var stream = asm.GetManifestResourceStream(name) ?? throw new FileNotFoundException($"{name}");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.Clone();
    }

    internal static ScriptBinding? Script(string id)
    {
        if (!Root.GetProperty("scripts").TryGetProperty(id, out var binding)) return null;
        uint address = checked(binding.GetProperty("base").GetUInt32() + Convert.ToUInt32(binding.GetProperty("offset").GetString(), 16)
            - (uint)binding.GetProperty("loadOffset").GetInt32());
        return new(binding.GetProperty("overlay").GetString()!, binding.GetProperty("kind").GetString()!, address,
            Convert.FromHexString(binding.GetProperty("originalHex").GetString()!));
    }

    internal static ScriptEvents? Events(string overlay, string path)
    {
        if (!File.Exists(path) || !Root.GetProperty("events").TryGetProperty(overlay, out var start)) return null;
        var entities = new Dictionary<string, int>(StringComparer.Ordinal);
        if (Root.GetProperty("entities").TryGetProperty(overlay, out var names))
            foreach (var entry in names.EnumerateArray())
                entities[entry[0].GetString()!] = entry[1].GetInt32();
        var rows = ScriptYaml.Read(File.ReadAllText(path), "events");
        return ScriptData.CompileEvents($"{overlay}:cutscene_events", rows, Convert.ToUInt32(start.GetString(), 16), entities);
    }
}
