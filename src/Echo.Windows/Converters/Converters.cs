using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Echo.Windows.Converters;

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is bool b ? !b : value;
    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        value is bool b ? !b : value;
}

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is true ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        DependencyProperty.UnsetValue; // one-way converter
}

/// <summary>Non-empty string / non-null / count&gt;0 → Visible (for shelf sections).</summary>
public sealed class HasValueVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        bool has = value switch
        {
            null => false,
            string s => !string.IsNullOrWhiteSpace(s),
            System.Collections.ICollection c => c.Count > 0,
            System.Collections.IEnumerable e => e.GetEnumerator().MoveNext(),
            _ => true,
        };
        return has ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        DependencyProperty.UnsetValue; // one-way converter
}

/// <summary>Cover URL / local file path → BitmapImage (null when absent/invalid).</summary>
public sealed class UrlToImageSourceConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, string language)
    {
        try
        {
            if (value is Uri uri) return new BitmapImage(uri);
            if (value is not string s || string.IsNullOrWhiteSpace(s)) return null;
            if (File.Exists(s)) return new BitmapImage(new Uri(Path.GetFullPath(s)));
            return new BitmapImage(new Uri(s, UriKind.Absolute));
        }
        catch { return null; }
    }
    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        DependencyProperty.UnsetValue;
}

/// <summary>DurationMs (long?) → "m:ss" text (empty when unknown/zero).</summary>
public sealed class MillisToDurationConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        long? ms = value switch
        {
            long l => l,
            int i => i,
            double d => (long)d,
            _ => null,
        };
        if (ms is null or <= 0) return "";
        var ts = TimeSpan.FromMilliseconds(ms.Value);
        return ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"m\:ss");
    }
    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        DependencyProperty.UnsetValue;
}

/// <summary>True → accent light-blue brush, false → neutral light gray (toggle icons).</summary>
public sealed class BoolToAccentBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is true
            ? new SolidColorBrush(global::Windows.UI.Color.FromArgb(255, 79, 179, 255))
            : new SolidColorBrush(global::Windows.UI.Color.FromArgb(255, 230, 230, 230));
    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        DependencyProperty.UnsetValue;
}

public sealed class BoolToPlayPauseConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is true ? "❚❚" : "▶";
    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        DependencyProperty.UnsetValue; // one-way converter
}
