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

        // Закрываем при потере фокуса (клик мимо)
        Deactivated += (s, e) =>
        {
            if (IsVisible)
            {
                Close();
            }
        };

        // При закрытии принудительно возвращаем фокус владельцу.
        // Используем Dispatcher.Post, чтобы активация произошла после того, 
        // как ОС обработает закрытие текущего окна.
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