using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Echo.Core.Services;

namespace Echo.Windows.ViewModels;

/// <summary>F28-F30/F32/F39/F41-F42 — settings surface bound 1:1 to SettingsService keys.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    public SettingsViewModel(SettingsService settings)
    {
        Settings = settings;
    }

    public SettingsService Settings { get; }

    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _importJson = "";

    public IReadOnlyList<string> ThemeOptions { get; } = new[] { "light", "dark", "system" };
    public IReadOnlyList<string> QualityOptions { get; } =
        new[] { "auto", "low", "normal", "high", "highest" };

    [RelayCommand]
    private void Save()
    {
        Settings.Save();
        StatusText = "Settings saved";
    }

    [RelayCommand]
    private void ExportSettings()
    {
        StatusText = Settings.ExportJson();
    }

    [RelayCommand]
    private void ImportSettings()
    {
        try
        {
            Settings.ImportJson(ImportJson);
            StatusText = "Settings imported";
        }
        catch (Exception ex) { StatusText = "Import failed: " + ex.Message; }
    }
}
