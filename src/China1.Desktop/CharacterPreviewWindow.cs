using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace China1.Desktop;

internal sealed class CharacterPreviewWindow : Window
{
    private readonly TextBlock state;

    public CharacterPreviewWindow()
    {
        Title = "China#1 Character";
        Width = 390; Height = 650; MinWidth = 300; MinHeight = 420;
        Background = new SolidColorBrush(Color.FromRgb(7, 9, 16));
        WindowStartupLocation = WindowStartupLocation.Manual;
        state = new TextBlock
        {
            Text = "LIVE CHARACTER PREVIEW\n\nWaiting for a supported live appearance snapshot and authentic local model assets.",
            Foreground = new SolidColorBrush(Color.FromRgb(169, 176, 199)), FontFamily = new FontFamily("Segoe UI Variable"), FontSize = 13,
            TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(42)
        };
        Content = state;
    }

    public void Dock(Window owner)
    {
        Left = owner.Left + owner.ActualWidth + 12;
        Top = owner.Top;
        Height = owner.ActualHeight;
        if (!IsVisible) Show(); else Activate();
    }
}
