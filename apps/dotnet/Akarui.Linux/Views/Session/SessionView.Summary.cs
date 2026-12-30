using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Linux.Views.Questions;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>The end of a session: what was new, what to look at again, and how each category went.</summary>
public sealed partial class SessionView
{
    /// <summary>The summary: what was new, what to look at again, each category's result, and "Study more". Progress is synced in the background.</summary>
    private void ShowSummary(SessionSummary summary)
    {
        progressBar.SetFraction(1);
        progressLabel.SetText("");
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
            column.Append(Ui.Centered(Ui.Muted(message, "body-large")));
        }

        if (!summary.IsEmpty)
        {
            var result = string.IsNullOrEmpty(summary.AccuracyText)
                ? summary.DurationText
                : $"{summary.AccuracyText} on the first try · {summary.DurationText}";
            column.Append(Ui.Centered(Ui.Text(result)));
        }

        if (summary.ReadableWordCount > 0)
        {
            column.Append(Ui.Centered(Ui.Text($"Newly readable words: {summary.ReadableWordCount}")));
        }

        AddSymbolGroup(column, "New characters", summary.NewSymbols);
        AddWordGroup(column, "New words", summary.NewWords);
        AddSymbolGroup(column, "To look at again", summary.MissedSymbols);

        if (summary.MissedSymbols.Count > 0)
        {
            column.Append(Ui.QuietButton("Review missed characters", () => Navigator.StartSession(summary.MissedSymbols)));
        }

        if (summary.MissedWords is { Count: > 0 } missedWords)
        {
            AddWordGroup(column, "Missed words", missedWords);
            column.Append(Ui.QuietButton("Review missed words", () => Navigator.StartSession(focus: new SessionFocus(Words: missedWords))));
        }

        if (!summary.IsQuick && summary.Categories.Count > 0)
        {
            column.Append(CreateCategoryResults(summary.Categories));
        }

        if (!summary.IsEmpty)
        {
            _ = AddReadingSuggestionAsync(column, summary);
        }

        var doneButton = Ui.QuietButton("Done", () => Navigator.ShowPageNamed(sourcePage));
        continueButton = Ui.PrimaryButton("Continue Learning", () => Navigator.StartSession());
        continueButton.SetVisible(!summary.IsEmpty && summary.CanContinue);
        var buttons = Ui.Row(10, doneButton, continueButton);
        buttons.SetHalign(Gtk.Align.Center);

        if (summary.IsEmpty || !summary.CanContinue)
        {
            continueButton = doneButton;
        }

        ShowStepContent(null, summary.Title, column, buttons);
        continueButton.GrabFocus();
        _ = SyncAfterSessionAsync();
    }

    /// <summary>Show a real, unopened text only when it contains material from this session.</summary>
    private async Task AddReadingSuggestionAsync(Gtk.Box column, SessionSummary summary)
    {
        var suggestion = await App.Reading.SuggestAfterStudyAsync(App.Engine, summary.NewSymbols, summary.NewWords);
        if (suggestion is null)
        {
            return;
        }

        var open = Ui.TextButton($"Read: {suggestion.Title} · {suggestion.ReadingMinutes} min", () =>
        {
            App.Reading.PendingText = suggestion.Uid;
            Navigator.ShowPageNamed("reading");
        });
        column.Append(open);
    }

    /// <summary>Exam results are separate from study and show exactly what was answered.</summary>
    private void ShowExamResult(ExamResult exam, string duration)
    {
        var column = Ui.Column(12);
        column.Append(Ui.Centered(Ui.Text($"{exam.Category} · {exam.Mode}")));
        column.Append(Ui.Centered(Ui.Heading(exam.ScoreText)));
        column.Append(Ui.Centered(Ui.Muted($"{exam.RightCount} right · {exam.QuestionCount - exam.RightCount} wrong · {duration}")));

        if (exam.ChangeText.Length > 0)
        {
            column.Append(Ui.Centered(Ui.Muted($"Compared with previous: {exam.ChangeText}")));
        }

        foreach (var skill in exam.Skills)
        {
            column.Append(Ui.Text($"{skill.Name} · {skill.ScoreText}"));
        }

        if (exam.Mistakes.Count > 0)
        {
            column.Append(Ui.Heading("Mistakes"));
            column.Append(Ui.QuietButton("Practice mistakes", () => Navigator.StartSession(focus: new SessionFocus(ExamMistakes: true))));

            // Large exams can contain thousands of errors. Build the visible list in batches.
            var mistakes = Ui.Column(12);
            var shown = 0;
            var more = Ui.Column(0);
            more.Append(Ui.TextButton("Show more mistakes", () => ShowMore()));
            column.Append(mistakes);
            column.Append(more);

            void ShowMore()
            {
                var next = Math.Min(shown + 30, exam.Mistakes.Count);
                while (shown < next)
                {
                    var mistake = exam.Mistakes[shown++];
                    var card = Ui.QuietButton(mistake.Symbol, async () => await new WordDetailDialog(App, Navigator).OpenAsync(mistake.WordId, mistake.Symbol));
                    card.SetChild(Ui.Japanese(mistake.Symbol, Theme, 28));
                    var answer = Ui.Muted($"Your answer: {mistake.Answer}");
                    var correct = Ui.Text($"Correct: {mistake.Correct}");
                    var labels = Ui.Column(4, answer, correct);
                    labels.SetHexpand(true);
                    mistakes.Append(Ui.Row(12, card, labels));
                }

                more.SetVisible(shown < exam.Mistakes.Count);
            }

            ShowMore();
        }

        var retake = Ui.QuietButton("Retake", () => Navigator.StartSession(focus: new SessionFocus(Retake: true)));
        continueButton = Ui.PrimaryButton("Done", () => Navigator.ShowPageNamed(sourcePage));
        var buttons = Ui.Row(10, retake, continueButton);
        buttons.SetHalign(Gtk.Align.Center);
        ShowStepContent(null, "Exam Complete", column, buttons);
        continueButton.GrabFocus();
    }

    /// <summary>A heading with a tile for each character; a tile opens the character's card. Nothing when there are no characters.</summary>
    private void AddSymbolGroup(Gtk.Box column, string title, IReadOnlyList<string> symbols)
    {
        if (symbols.Count == 0)
        {
            return;
        }

        var heading = Ui.Centered(Ui.Muted(title, "caption-text"));
        var group = Ui.WrappingRow(6, centersLines: true);

        if (symbols.Count == 1)
        {
            group.SetHalign(Gtk.Align.Center);
        }

        foreach (var symbol in symbols)
        {
            var button = Gtk.Button.New();
            button.SetChild(Ui.Japanese(symbol, Theme, 32));
            button.AddCssClass("tile");
            button.SetTooltipText($"Open the card for {symbol}");
            button.OnClicked += async (_, _) => await Navigator.OpenCharacterAsync(symbol);
            group.Append(button);
        }

        column.Append(Ui.Column(6, heading, group));
    }

    /// <summary>The words met for the first time. Nothing when there are none.</summary>
    private void AddWordGroup(Gtk.Box column, string title, IReadOnlyList<string> words)
    {
        if (words.Count == 0)
        {
            return;
        }

        var heading = Ui.Centered(Ui.Muted(title, "caption-text"));
        var group = Ui.WrappingRow(18, centersLines: true);

        if (words.Count == 1)
        {
            group.SetHalign(Gtk.Align.Center);
        }

        foreach (var word in words)
        {
            group.Append(Ui.Japanese(word, Theme, Ui.TitleSize));
        }

        column.Append(Ui.Column(6, heading, group));
    }

    /// <summary>How many answers were right in each category, as two columns.</summary>
    private static Gtk.Grid CreateCategoryResults(IReadOnlyList<CategoryResult> categories)
    {
        var grid = Gtk.Grid.New();
        grid.SetColumnSpacing(16);
        grid.SetRowSpacing(6);
        grid.SetHalign(Gtk.Align.Center);
        grid.SetMarginTop(8);

        for (var index = 0; index < categories.Count; index++)
        {
            var category = categories[index];
            grid.Attach(Ui.Text(category.Name), 0, index, 1, 1);
            grid.Attach(Ui.Muted($"{category.RightCount} of {category.AnswerCount}"), 1, index, 1, 1);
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
