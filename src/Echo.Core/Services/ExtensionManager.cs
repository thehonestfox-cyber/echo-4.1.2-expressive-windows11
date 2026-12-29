using System.Text.Json;
using Echo.Core.Clients;
using Echo.Core.Models;

namespace Echo.Core.Services;

/// <summary>
/// F14/F15 — mirror of ExtensionLoader + repo/* on Windows.
/// Android loads DEX code from .eapk packages; Windows CANNOT execute Android
/// bytecode, so this loader reads .echoext.json manifests only and registers
/// metadata (builtin Offline/Unified are native code, always available).
/// No remote code is ever executed. Enable/disable persist in extensions.json.
/// </summary>
public sealed partial class ExtensionManager : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private readonly string _folder;
    private readonly string _stateFile;

    public ExtensionManager(string? folder = null)
    {
        _folder = folder ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Echo", "extensions");
        Directory.CreateDirectory(_folder);
        _stateFile = Path.Combine(_folder, "extensions.json");
    }

    public string Folder => _folder;
    public System.Collections.ObjectModel.ObservableCollection<ExtensionMetadata> Discovered { get; } = new();

    private HashSet<string> LoadDisabled()
    {
        if (!File.Exists(_stateFile)) return new HashSet<string>();
        try
        {
            var doc = JsonDocument.Parse(File.ReadAllText(_stateFile));
            return doc.RootElement.ValueKind == JsonValueKind.Array
                ? doc.RootElement.EnumerateArray().Select(e => e.GetString() ?? "").ToHashSet()
                : new HashSet<string>();
        }
        catch { return new HashSet<string>(); }
    }

    private void SaveDisabled(HashSet<string> disabled) =>
        File.WriteAllText(_stateFile, JsonSerializer.Serialize(disabled));

    /// <summary>Discovers *.echoext.json manifests (Windows format F15).</summary>
    public void Discover()
    {
        Discovered.Clear();
        var disabled = LoadDisabled();
        foreach (var file in Directory.EnumerateFiles(_folder, "*.echoext.json"))
        {
            try
            {
                var meta = JsonSerializer.Deserialize<ExtensionMetadata>(File.ReadAllText(file), JsonOpts);
                if (meta is null) continue;
                Discovered.Add(meta with { IsEnabled = !disabled.Contains(meta.Id) });
            }
            catch { /* invalid manifest: skipped like InvalidExtensionListException paths */ }
        }
    }

    public void SetEnabled(ExtensionMetadata meta, bool enabled)
    {
        var disabled = LoadDisabled();
        if (enabled) disabled.Remove(meta.Id); else disabled.Add(meta.Id);
        SaveDisabled(disabled);
        int i = Discovered.IndexOf(meta);
        if (i >= 0) Discovered[i] = meta with { IsEnabled = enabled };
    }

    /// <summary>Parses a repo list file/URL content (list of metadata JSON) — mirror of ExtensionParser over repo JSON.</summary>
    public static IReadOnlyList<ExtensionMetadata> ParseRepoJson(string json)
    {
        var list = JsonSerializer.Deserialize<List<ExtensionMetadata>>(json, JsonOpts);
        return list ?? throw new EchoException("Invalid extension list");
    }

    /// <summary>Imports an .echoext.json manifest file into the extensions folder.</summary>
    public ExtensionMetadata ImportManifest(string sourcePath)
    {
        // Android .eapk packages are DEX bytecode for the Android runtime:
        // they can NEVER load on Windows (different VM/OS), so say so plainly
        // instead of failing obscurely. Windows extensions are native C#
        // implementations; third-party ones ship .echoext.json manifests.
        if (string.Equals(Path.GetExtension(sourcePath), ".eapk", StringComparison.OrdinalIgnoreCase))
            throw new EchoException(
                "Android extension packages (.eapk) cannot run on Windows: they contain Android/DEX bytecode for a different operating system and runtime. " +
                "Windows extensions must be native Windows implementations; additional ones are distributed as .echoext.json manifests. " +
                "Built-in Windows extensions (Offline, Unified, iTunes, Deezer, Radio Browser) are listed above.");
        var meta = JsonSerializer.Deserialize<ExtensionMetadata>(File.ReadAllText(sourcePath), JsonOpts)
            ?? throw new EchoException("Invalid extension manifest");
        if (string.IsNullOrWhiteSpace(meta.Id) || string.IsNullOrWhiteSpace(meta.Name))
            throw new EchoException("Invalid extension manifest: 'id' and 'name' fields are required");
        var dest = Path.Combine(_folder, $"{meta.Id}.echoext.json");
        File.Copy(sourcePath, dest, overwrite: true);
        Discover();
        return meta;
    }

    public void Uninstall(ExtensionMetadata meta)
    {
        var file = Path.Combine(_folder, $"{meta.Id}.echoext.json");
        if (File.Exists(file)) File.Delete(file);
        var disabled = LoadDisabled();
        disabled.Remove(meta.Id);
        SaveDisabled(disabled);
        Discover();
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };
}
