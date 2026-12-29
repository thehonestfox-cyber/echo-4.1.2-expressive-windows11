using Microsoft.UI.Xaml.Controls;

namespace Echo.Windows.Views;

/// <summary>Search placeholder — page contents (query box, history, quick
/// results, results) and its ViewModel removed from code per user request
/// (2026-12-29); the page and its navigation entry remain, to be rebuilt
/// from scratch.</summary>
public sealed partial class SearchPage : Page
{
    public SearchPage()
    {
        InitializeComponent();
    }
}
