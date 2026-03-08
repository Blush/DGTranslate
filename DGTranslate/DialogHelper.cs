using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Layout;
using DGTranslate.Resources;

namespace DGTranslate;

public static class DialogHelper
{
    public static async Task<bool> ShowConfirmAsync(this Window parent, string title, string message)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 300,
            Height = 150,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            Content = new StackPanel
            {
                Margin = new Avalonia.Thickness(20),
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Spacing = 10,
                        Children =
                        {
                            new Button { Content = AppResources.GetString("Dialog_Yes", "Yes"), Tag = true },
                            new Button { Content = AppResources.GetString("Dialog_No", "No"), Tag = false }
                        }
                    }
                }
            }
        };

        bool result = false;
        var buttons = ((StackPanel)((StackPanel)dialog.Content).Children[1]).Children;
        foreach (Button btn in buttons)
        {
            btn.Click += (s, e) =>
            {
                result = (bool)btn.Tag!;
                dialog.Close();
            };
        }

        await dialog.ShowDialog(parent);
        return result;
    }

    public static async Task ShowMessageAsync(this Window parent, string title, string message)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 300,
            Height = 150,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            Content = new StackPanel
            {
                Margin = new Avalonia.Thickness(20),
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new Button
                    {
                        Content = AppResources.GetString("Dialog_Ok", "OK"),
                        HorizontalAlignment = HorizontalAlignment.Right
                    }
                }
            }
        };

        ((Button)((StackPanel)dialog.Content).Children[1]).Click += (s, e) => dialog.Close();

        await dialog.ShowDialog(parent);
    }
}
