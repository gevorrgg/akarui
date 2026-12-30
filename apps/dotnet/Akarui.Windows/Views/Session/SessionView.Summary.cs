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
        progressLabel.Text = "";
        if (summary.Exam is ExamResult exam)
        {
            ShowExamResult(exam, summary.DurationText);
            _ = SyncAfterSessionAsync();
            return;
        }

        var column = Ui.Column(summary.IsQuick ? 8 : Theme.Gap);

        var message = summary.EmptyText ?? summary.Text;
        if (!string.IsNullOrEmpty(message))
        {
            var text = Ui.Muted(message, Theme, Ui.BodyLargeSize);
            text.HorizontalAlignment = HorizontalAlignment.Center;
            text.TextAlignment = TextAlignment.Center;
            column.Children.Add(text);
        }

        if (!summary.IsEmpty)
        {
            var result = string.IsNullOrEmpty(summary.AccuracyText)
                ? summary.DurationText
                : $"{summary.AccuracyText} on the first try · {summary.DurationText}";
            column.Children.Add(Ui.Centered(Ui.Text(result, Theme)));
        }

        if (summary.ReadableWordCount > 0)
        {
            column.Children.Add(Ui.Centered(Ui.Text($"Newly readable words: {summary.ReadableWordCount}", Theme)));
        }

        AddSymbolGroup(column, "New characters", summary.NewSymbols);
        AddWordGroup(column, "New words", summary.NewWords);
        AddSymbolGroup(column, "To look at again", summary.MissedSymbols);

        if (summary.MissedSymbols.Count > 0)
        {
            column.Children.Add(Ui.QuietButton("Review missed characters", (_, _) => Navigator.StartSession(summary.MissedSymbols)));
        }

        if (summary.MissedWords is { Count: > 0 } missedWords)
        {
            AddWordGroup(column, "Missed words", missedWords);
            column.Children.Add(Ui.QuietButton("Review missed words", (_, _) => Navigator.StartSession(focus: new SessionFocus(Words: missedWords))));
        }

        if (!summary.IsQuick && summary.Categories.Count > 0)
        {
            column.Children.Add(CreateCategoryResults(summary.Categories));
        }

        if (!summary.IsEmpty)
        {
            _ = AddReadingSuggestionAsync(column, summary);
        }

        var doneButton = Ui.QuietButton("Done", (_, _) => Navigator.ShowPageNamed(sourcePage));
        continueButton = Ui.PrimaryButton("Continue Learning", (_, _) => Navigator.StartSession());
        continueButton.Visibility = summary.IsEmpty || !summary.CanContinue ? Visibility.Collapsed : Visibility.Visible;
        var buttons = Ui.Row(10, doneButton, continueButton);
        buttons.HorizontalAlignment = HorizontalAlignment.Center;
        buttons.Margin = new Thickness(0, 12, 0, 0);

        if (summary.IsEmpty || !summary.CanContinue)
        {
            continueButton = doneButton;
        }

        ShowStepContent(null, summary.Title, column, buttons);
        continueButton.Loaded += (_, _) => continueButton?.Focus(FocusState.Programmatic);
        _ = SyncAfterSessionAsync();
    }

    /// <summary>Show a real, unopened text only when it contains material from this session.</summary>
    private async Task AddReadingSuggestionAsync(StackPanel column, SessionSummary summary)
    {
        var suggestion = await App.Reading.SuggestAfterStudyAsync(App.Engine, summary.NewSymbols, summary.NewWords);
        if (suggestion is null)
        {
            return;
        }

        var open = Ui.TextButton($"Read: {suggestion.Title} · {suggestion.ReadingMinutes} min", (_, _) =>
        {
            App.Reading.PendingText = suggestion.Uid;
            Navigator.ShowPageNamed("reading");
        });
        column.Children.Add(open);
    }

    /// <summary>Exam results are separate from study and show exactly what was answered.</summary>
    private void ShowExamResult(ExamResult exam, string duration)
    {
        var column = Ui.Column(12);
        column.Children.Add(Ui.Centered(Ui.Text($"{exam.Category} · {exam.Mode}", Theme)));
        column.Children.Add(Ui.Centered(Ui.Heading(exam.ScoreText, Theme)));
        column.Children.Add(Ui.Centered(Ui.Muted($"{exam.RightCount} right · {exam.QuestionCount - exam.RightCount} wrong · {duration}", Theme)));

        if (exam.ChangeText.Length > 0)
        {
            column.Children.Add(Ui.Centered(Ui.Muted($"Compared with previous: {exam.ChangeText}", Theme)));
        }

        foreach (var skill in exam.Skills)
        {
            column.Children.Add(Ui.Text($"{skill.Name} · {skill.ScoreText}", Theme));
        }

        if (exam.Mistakes.Count > 0)
        {
            column.Children.Add(Ui.Heading("Mistakes", Theme));
            column.Children.Add(Ui.QuietButton("Practice mistakes", (_, _) => Navigator.StartSession(focus: new SessionFocus(ExamMistakes: true))));

            // Large exams can contain thousands of errors. Build the visible list in batches.
            var mistakes = Ui.Column(12);
            var shown = 0;
            var more = Ui.Column(0);
            more.Children.Add(Ui.TextButton("Show more mistakes", (_, _) => ShowMore()));
            column.Children.Add(mistakes);
            column.Children.Add(more);

            void ShowMore()
            {
                var next = Math.Min(shown + 30, exam.Mistakes.Count);
                while (shown < next)
                {
                    var mistake = exam.Mistakes[shown++];
                    var card = Ui.QuietButton(mistake.Symbol, async (_, _) => await new WordDetailDialog(App, Navigator).OpenAsync(mistake.WordId, mistake.Symbol));
                    card.Content = Ui.Japanese(mistake.Symbol, Theme, 28);
                    var answer = Ui.Muted($"Your answer: {mistake.Answer}", Theme);
                    var correct = Ui.Text($"Correct: {mistake.Correct}", Theme);
                    var row = new Grid { ColumnSpacing = 12 };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    var labels = Ui.Column(4, answer, correct);
                    Grid.SetColumn(labels, 1);
                    row.Children.Add(card);
                    row.Children.Add(labels);
                    mistakes.Children.Add(row);
                }

                more.Visibility = shown < exam.Mistakes.Count ? Visibility.Visible : Visibility.Collapsed;
            }

            ShowMore();
        }

        var retake = Ui.QuietButton("Retake", (_, _) => Navigator.StartSession(focus: new SessionFocus(Retake: true)));
        continueButton = Ui.PrimaryButton("Done", (_, _) => Navigator.ShowPageNamed(sourcePage));
        var buttons = Ui.Row(10, retake, continueButton);
        buttons.HorizontalAlignment = HorizontalAlignment.Center;
        ShowStepContent(null, "Exam Complete", column, buttons);
        continueButton.Loaded += (_, _) => continueButton?.Focus(FocusState.Programmatic);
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
    private void AddWordGroup(StackPanel column, string title, IReadOnlyList<string> words)
    {
        if (words.Count == 0)
        {
            return;
        }

        var heading = Ui.Centered(Ui.Muted(title, Theme, Ui.CaptionSize));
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
