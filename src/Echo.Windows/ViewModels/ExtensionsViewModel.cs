using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Echo.Core.Extensions;
using Echo.Core.Models;
using Echo.Core.Services;

namespace Echo.Windows.ViewModels;

/// <summary>F14/F15/F31 — extensions list: builtin (Offline/Unified) + discovered .echoext.json manifests.</summary>
public sealed partial class ExtensionsViewModel : ObservableObject
{
    private readonly ExtensionManager _manager;
    private readonly OfflineExtensionClient _offline;
    private readonly UnifiedExtensionClient _unified;

    private readonly ItunesPreviewExtension? _itunes;
    private readonly DeezerPreviewExtension? _deezer;
    private readonly RadioBrowserExtension? _radio;
    private readonly YoutubeMusicExtension? _ytmusic;
    private readonly CombineExtension? _combine;

    public ExtensionsViewModel(ExtensionManager manager, OfflineExtensionClient offline, UnifiedExtensionClient unified,
        ItunesPreviewExtension? itunes = null, DeezerPreviewExtension? deezer = null, RadioBrowserExtension? radio = null,
        YoutubeMusicExtension? ytmusic = null, CombineExtension? combine = null)
    {
        _manager = manager;
        _offline = offline;
        _unified = unified;
        _itunes = itunes;
        _deezer = deezer;
        _radio = radio;
        _ytmusic = ytmusic;
        _combine = combine;
        Refresh();
    }

    [ObservableProperty] private string _errorText = "";
    [ObservableProperty] private string _statusText = "";

    public ObservableCollection<ExtensionMetadata> Builtin { get; } = new();
    public ObservableCollection<ExtensionMetadata> Discovered => _manager.Discovered;
    public ExtensionManager Manager => _manager;
    public OfflineExtensionClient Offline => _offline;

    public void Refresh()
    {
        Builtin.Clear();
        Builtin.Add(_offline.Metadata);
        Builtin.Add(_unified.Metadata);
        if (_itunes is not null) Builtin.Add(_itunes.Metadata);
        if (_deezer is not null) Builtin.Add(_deezer.Metadata);
        if (_radio is not null) Builtin.Add(_radio.Metadata);
        if (_ytmusic is not null) Builtin.Add(_ytmusic.Metadata);
        if (_combine is not null) Builtin.Add(_combine.Metadata);
        _manager.Discover();
    }

    [RelayCommand]
    private void ToggleEnabled(ExtensionMetadata? meta)
    {
        if (meta is null) return;
        _manager.SetEnabled(meta, !meta.IsEnabled);
        StatusText = $"{meta.Name}: {(meta.IsEnabled ? "enabled" : "disabled")}";
    }

    [RelayCommand]
    private void Uninstall(ExtensionMetadata? meta)
    {
        if (meta is null) return;
        _manager.Uninstall(meta);
        StatusText = $"{meta.Name} uninstalled";
    }

    /// <summary>Imports a manifest file chosen in the UI (file picker in ExtensionsPage).</summary>
    public void ImportManifestFile(string path)
    {
        try
        {
            var meta = _manager.ImportManifest(path);
            StatusText = $"{meta.Name} imported";
            ErrorText = "";
        }
        catch (Exception ex) { ErrorText = ex.Message; }
    }

    [RelayCommand]
    private void RefreshAll() => Refresh();
}
