using Echo.Core.Services;
using Echo.Windows.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Echo.Windows.Views;

public sealed partial class DownloadsPage : Page
{
    public DownloadsViewModel ViewModel { get; private set; } = null!;

    public DownloadsPage()
    {
        InitializeComponent();
        ViewModel = App.Get<DownloadsViewModel>();
        DataContext = ViewModel;
    }

    private static DownloadEntry? EntryOf(object? sender) =>
        (sender as Button)?.Tag as DownloadEntry;

    private void Cancel_Click(object sender, RoutedEventArgs e) =>
        ViewModel.CancelCommand.Execute(EntryOf(sender));

    private void Restart_Click(object sender, RoutedEventArgs e) =>
        ViewModel.RestartCommand.Execute(EntryOf(sender));

    private void Delete_Click(object sender, RoutedEventArgs e) =>
        ViewModel.DeleteCommand.Execute(EntryOf(sender));
}
