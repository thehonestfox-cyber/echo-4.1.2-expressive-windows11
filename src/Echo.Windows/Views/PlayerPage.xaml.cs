using Echo.Core.Models;
using Echo.Windows.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Echo.Windows.Views;

public sealed partial class PlayerPage : Page
{
    public PlayerViewModel ViewModel { get; private set; } = null!;

    public PlayerPage()
    {
        InitializeComponent();
        ViewModel = App.Get<PlayerViewModel>();
        DataContext = ViewModel;
    }

    private void SeekSlider_PointerReleased(object sender, PointerRoutedEventArgs e) =>
        ViewModel.SeekToPositionCommand.Execute(null);

    private void Queue_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is Track track)
            ViewModel.PlayFromQueueCommand.Execute(track);
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Track track })
            ViewModel.RemoveFromQueueCommand.Execute(track);
    }
}
