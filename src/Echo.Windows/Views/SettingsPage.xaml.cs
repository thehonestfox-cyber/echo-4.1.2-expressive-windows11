using Echo.Core.Services;
using Echo.Windows.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Echo.Windows.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsViewModel ViewModel { get; private set; } = null!;

    public SettingsPage()
    {
        InitializeComponent();
        ViewModel = App.Get<SettingsViewModel>();
        DataContext = ViewModel;
        ViewModel.Settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SettingsService.Theme))
                ApplyTheme();
        };
    }

    private void ApplyTheme()
    {
        if (App.MainWindowInstance is not { } w) return;
        var theme = ViewModel.Settings.Theme switch
        {
            "light" => ElementTheme.Light,
            "dark" => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        try { ((FrameworkElement)w.Content).RequestedTheme = theme; } catch { /* older hosts */ }
    }
}
