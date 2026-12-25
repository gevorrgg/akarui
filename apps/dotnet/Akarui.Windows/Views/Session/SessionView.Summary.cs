using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Akarui.Windows.Views.Questions;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.System;

namespace Akarui.Windows.Views;

/// <summary>The end of a session: what was new, what to look at again, and how each category went.</summary>
public sealed partial class SessionView
{
    /// <summary>The summary: what was new, what to look at again, each category's result, and "Study more". Progress is synced in the background.</summary>
    private void ShowSummary(SessionSummary summary)
    {
        progressBar.Value = 1;
        var column = Ui.Column(Theme.Gap);

        if (!string.IsNullOrEmpty(summary.Text))
        {
            var text = Ui.Muted(summary.Text, Theme, Ui.BodyLargeSize);
            text.HorizontalAlignment = HorizontalAlignment.Center;
            text.TextAlignment = TextAlignment.Center;
            column.Children.Add(text);
        }

        AddSymbolGroup(column, "New", summary.NewSymbols);
        AddWordGroup(column, summary.NewWords);
        AddSymbolGroup(column, "To look at again", summary.MissedSymbols);

        if (summary.Categories.Count > 0)
        {
            column.Children.Add(CreateCategoryResults(summary.Categories));
        }

        var doneButton = Ui.QuietButton("Done", (_, _) => Navigator.ShowLearn());
        continueButton = Ui.PrimaryButton(summary.IsEmpty ? "Back" : "Study more", (_, _) => StudyMoreOrLeave(summary));
        var buttons = Ui.Row(10, doneButton, continueButton);
        buttons.HorizontalAlignment = HorizontalAlignment.Center;
        buttons.Margin = new Thickness(0, 12, 0, 0);

        ShowStepContent(null, summary.Title, column, buttons);
        continueButton.Loaded += (_, _) => continueButton?.Focus(FocusState.Programmatic);
        _ = SyncAfterSessionAsync();
    }

    /// <summary>Starts another session like this one, or goes back when this one had nothing to study.</summary>
    private void StudyMoreOrLeave(SessionSummary summary)
    {
        if (summary.IsEmpty)
        {
            Navigator.ShowLearn();

            return;
        }

        // Again, about the same: the same characters, session type, kind or exercise.
        Navigator.StartSession(onlySymbols, focus);
    }

    /// <summary>A heading with a tile for each character; a tile opens the character's card. Nothing when there are no characters.</summary>
    private void AddSymbolGroup(StackPanel column, string title, IReadOnlyList<string> symbols)
    {
        if (symbols.Count == 0)
        {
            return;
        }

        var heading = Ui.Muted(title, Theme, Ui.CaptionSize);
        heading.HorizontalAlignment = HorizontalAlignment.Center;
        var group = new WrapPanel { Spacing = 6, CentersLines = true };

        foreach (var symbol in symbols)
        {
            var button = new Button
            {
                Content = Ui.Japanese(symbol, Theme, 32),
                Background = new SolidColorBrush(Theme.Surface),
                CornerRadius = new CornerRadius(Theme.ControlRadius),
                Padding = new Thickness(10, 2, 10, 4),
            };

            AutomationProperties.SetName(button, $"Open the card for {symbol}");
            button.Click += async (_, _) => await Navigator.OpenCharacterAsync(symbol);
            group.Children.Add(button);
        }

        column.Children.Add(Ui.Column(6, heading, group));
    }

    /// <summary>The words met for the first time. Nothing when there are none.</summary>
    private void AddWordGroup(StackPanel column, IReadOnlyList<string> words)
    {
        if (words.Count == 0)
        {
            return;
        }

        var heading = Ui.Centered(Ui.Muted("New words", Theme, Ui.CaptionSize));
        var group = Ui.WrappingRow(18, words.Select(word => Ui.Japanese(word, Theme, Ui.TitleSize)));
        group.CentersLines = true;
        column.Children.Add(Ui.Column(6, heading, group));
    }

    /// <summary>How many answers were right in each category, as two columns.</summary>
    private Grid CreateCategoryResults(IReadOnlyList<CategoryResult> categories)
    {
        var grid = new Grid { ColumnSpacing = 16, RowSpacing = 6, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        for (var index = 0; index < categories.Count; index++)
        {
            var category = categories[index];
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var name = Ui.Text(category.Name, Theme);
            var result = Ui.Muted($"{category.RightCount} of {category.AnswerCount}", Theme);
            Grid.SetRow(name, index);
            Grid.SetRow(result, index);
            Grid.SetColumn(result, 1);
            grid.Children.Add(name);
            grid.Children.Add(result);
        }

        return grid;
    }

    /// <summary>Shares the new progress through the sync folder, if one is chosen.</summary>
    private async Task SyncAfterSessionAsync()
    {
        try
        {
            await App.SyncIfConfiguredAsync();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or EngineException)
        {
            // The sync folder is not reachable now; the next sync tries again.
        }
    }
}
