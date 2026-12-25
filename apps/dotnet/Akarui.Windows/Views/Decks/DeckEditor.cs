using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Akarui.Windows.Views;

/// <summary>
/// The name, description and kanji of a deck of the learner's own, in a dialog. Kanji are typed or
/// pasted; the engine keeps each known kanji once and drops anything else.
/// </summary>
public static class DeckEditor
{
    public static async Task<DeckDetail?> EditAsync(
        INavigator navigator,
        Theme theme,
        string heading,
        string name,
        string description,
        string symbols,
        Func<string, string, string, Task<DeckDetail>> save)
    {
        var nameBox = new TextBox { Header = "Name", Text = name };
        var descriptionBox = new TextBox { Header = "Description (optional)", Text = description };
        var kanjiBox = new TextBox
        {
            Header = "Kanji",
            Text = symbols,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 120,
            FontFamily = theme.CharacterFont,
            FontSize = 22,
            Language = "ja",
        };
        var note = Ui.Muted("Type or paste kanji. Only kanji are kept, each once. Progress with them is shared with every other lesson.", theme, Ui.CaptionSize);
        var error = Ui.Text("", theme, Ui.CaptionSize, theme.Missed);
        error.Visibility = Visibility.Collapsed;

        var dialog = new ContentDialog
        {
            Title = heading,
            Content = Ui.Column(12, nameBox, descriptionBox, kanjiBox, note, error),
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = name.Trim().Length > 0,
            XamlRoot = navigator.XamlRoot,
            RequestedTheme = theme.ElementTheme,
        }.OpeningSmoothly(theme.UsesAnimations);

        nameBox.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = nameBox.Text.Trim().Length > 0;
        DeckDetail? saved = null;

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            // The dialog stays open until the engine has saved the deck, and shows what went wrong if not.
            var deferral = args.GetDeferral();

            try
            {
                saved = await save(nameBox.Text.Trim(), descriptionBox.Text.Trim(), kanjiBox.Text);
            }
            catch (Exception failure)
            {
                error.Text = failure.Message;
                error.Visibility = Visibility.Visible;
                args.Cancel = true;
            }
            finally
            {
                deferral.Complete();
            }
        };

        await dialog.ShowAsync();

        return saved;
    }
}
