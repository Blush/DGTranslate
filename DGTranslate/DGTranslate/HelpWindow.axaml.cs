using Avalonia.Controls;
using Avalonia.Interactivity;

namespace DGTranslate;

public partial class HelpWindow : Window
{
    public HelpWindow()
    {
        InitializeComponent();
        KeyDown += (s, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Escape) Close();
        };

        // Close when focus is lost (click outside)
        Deactivated += (s, e) =>
        {
            if (IsVisible)
            {
                Close();
            }
        };

        // On close, force focus back to the owner.
        // Use Dispatcher.Post so activation happens after the OS processes the close.
        Closed += (s, e) =>
        {
            if (Owner is Window owner)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    owner.Activate();
                    owner.Focus();
                });
            }
        };
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
