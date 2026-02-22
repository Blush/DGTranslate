using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using DGTranslate.Resources;

namespace DGTranslate;

public static class DialogExtensions
{
    public static async Task ShowMessageAsync(this Window owner, string title, string message, string? details = null)
    {
        var dlg = BuildDialogWindow(title, message, details, buttons: DialogButtons.Ok);
        await dlg.ShowDialog(owner);
    }

    public static async Task<bool> ShowConfirmAsync(this Window owner, string title, string message, string? details = null,
                                                    string? okText = null, string? cancelText = null)
    {
        okText ??= AppResources.GetString("Dialog_Ok", "OK");
        cancelText ??= AppResources.GetString("Dialog_Cancel", "Cancel");
        var dlg = BuildDialogWindow(title, message, details, DialogButtons.OkCancel, okText, cancelText);
        var result = await dlg.ShowDialog<bool?>(owner);
        return result == true;
    }

    public static Task ShowExceptionAsync(this Window owner, string title, Exception ex)
        => owner.ShowMessageAsync(title, ex.Message, ex.ToString());

    private enum DialogButtons { Ok, OkCancel }

    private static Window BuildDialogWindow(string title, string message, string? details, DialogButtons buttons,
                                            string? okText = null, string? cancelText = null)
    {
        okText ??= AppResources.GetString("Dialog_Ok", "OK");
        cancelText ??= AppResources.GetString("Dialog_Cancel", "Cancel");
        var dlg = new Window
        {
            Title = title,
            Width = 520,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        var root = new StackPanel { Margin = new Thickness(16), Spacing = 12 };

        root.Children.Add(new TextBlock
        {
            Text = message,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });

        if (!string.IsNullOrWhiteSpace(details))
        {
            var expander = new Expander { Header = AppResources.GetString("Dialog_Details", "Details"), IsExpanded = false };
            expander.Content = new ScrollViewer
            {
                Height = 180,
                Content = new TextBox
                {
                    Text = details,
                    IsReadOnly = true,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                }
            };
            root.Children.Add(expander);
        }

        var buttonsPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };

        var ok = new Button { Content = okText, MinWidth = 88 };
        ok.Click += (_, __) => dlg.Close(true);
        buttonsPanel.Children.Add(ok);

        if (buttons == DialogButtons.OkCancel)
        {
            var cancel = new Button { Content = cancelText, MinWidth = 88 };
            cancel.Click += (_, __) => dlg.Close(false);
            buttonsPanel.Children.Add(cancel);
        }

        dlg.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) dlg.Close(false);
            if (e.Key == Key.Enter)  dlg.Close(true);
        };

        root.Children.Add(buttonsPanel);
        dlg.Content = root;
        return dlg;
    }
}
