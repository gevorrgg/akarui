using System.Globalization;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Shared.Reading;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Akarui.Windows.Views.Reading;

/// <summary>The buttons in the reader's header bar: marking the text as read, and the text size and furigana options.</summary>
public sealed partial class ReaderPage
{
    private UIElement CreateFinishedButton()
    {
        finishedButton.Content = Ui.Icon(Glyphs.Check, 14);
        finishedButton.Width = 36;
        finishedButton.Height = 36;
        finishedButton.Padding = new Thickness(0);
        finishedButton.CornerRadius = new CornerRadius(18);
        finishedButton.IsEnabled = document is not null;
        finishedButton.Click += (_, _) =>
        {
            if (!isUpdatingFinished)
            {
                _ = SetFinishedAsync(finishedButton.IsChecked == true);
            }
        };
        ShowFinished();

        return finishedButton;
    }

    private void ShowFinished()
    {
        isUpdatingFinished = true;
        finishedButton.IsEnabled = document is not null;
        finishedButton.IsChecked = IsFinished;
        var name = IsFinished ? "Read. Click to Mark It Unread" : "Mark as Read";
        ToolTipService.SetToolTip(finishedButton, name);
        AutomationProperties.SetName(finishedButton, name);
        isUpdatingFinished = false;
    }

    private async Task SetFinishedAsync(bool isFinished)
    {
        await Reading.SetFinishedAsync(uid, isFinished);
        ShowFinished();
        BuildFooterButton();
    }

    /// <summary>As in a reading app: the look of the text in one menu, size and furigana.</summary>
    private UIElement CreateOptionsButton()
    {
        var flyout = new Flyout { Content = hiragana ? TextSizeStepper() : Ui.Column(12, TextSizeStepper(), Ui.Divider(Theme), FuriganaChoices()) };
        var button = Ui.IconButton(Glyphs.TextSize, "Text Options", (sender, _) => flyout.ShowAt((FrameworkElement)sender), 36);

        return button;
    }

    /// <summary>Smaller, the size in points, Larger.</summary>
    private StackPanel TextSizeStepper()
    {
        var smaller = Ui.IconButton(ZoomOutGlyph, "Smaller Text (Ctrl+−)", (_, _) => ChangeSize(-2), 32);
        var larger = Ui.IconButton(ZoomInGlyph, "Larger Text (Ctrl++)", (_, _) => ChangeSize(2), 32);
        ShowSize();

        return Ui.Centered(Ui.Row(4, smaller, sizeText, larger));
    }

    /// <summary>A radio button per furigana mode; choosing one saves it and lays the text out again.</summary>
    private RadioButtons FuriganaChoices()
    {
        var furigana = new RadioButtons { Header = "Furigana" };

        foreach (var mode in Enum.GetValues<FuriganaMode>())
        {
            furigana.Items.Add(new RadioButton { Content = mode.Label(), Tag = mode.Raw() });
        }

        furigana.SelectedIndex = Array.IndexOf(Enum.GetValues<FuriganaMode>(), Mode);
        furigana.SelectionChanged += (_, _) =>
        {
            if (furigana.SelectedItem is RadioButton { Tag: string raw } && raw != Mode.Raw())
            {
                app.SavePreferences(app.Preferences with { Reading = Choices with { Furigana = raw } });
                RebuildKeepingPosition();
            }
        };

        return furigana;
    }

    private void ShowSize() => sizeText.Text = ((int)TextSize).ToString(CultureInfo.CurrentCulture);

    private void ChangeSize(double change)
    {
        var size = Math.Clamp(TextSize + change, SmallestSize, LargestSize);

        if (size == TextSize)
        {
            return;
        }

        app.SavePreferences(app.Preferences with { Reading = Choices with { TextSize = size } });
        ShowSize();
        RebuildKeepingPosition();
    }
}
