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
        var column = Ui.Column(Theme.Gap);

        if (!string.IsNullOrEmpty(summary.Text))
        {
            column.Append(Ui.Centered(Ui.Muted(summary.Text, "body-large")));
        }

        AddSymbolGroup(column, "New", summary.NewSymbols);
        AddWordGroup(column, summary.NewWords);
        AddSymbolGroup(column, "To look at again", summary.MissedSymbols);

        if (summary.Categories.Count > 0)
        {
            column.Append(CreateCategoryResults(summary.Categories));
        }

        var doneButton = Ui.QuietButton("Done", Navigator.ShowLearn);
        var continueLabel = summary.IsEmpty ? "Back" : "Study more";
        continueButton = Ui.PrimaryButton(continueLabel, () => StudyMoreOrLeave(summary));
        var buttons = Ui.Row(10, doneButton, continueButton);
        buttons.SetHalign(Gtk.Align.Center);

        ShowStepContent(null, summary.Title, column, buttons);
        continueButton.GrabFocus();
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
    private void AddSymbolGroup(Gtk.Box column, string title, IReadOnlyList<string> symbols)
    {
        if (symbols.Count == 0)
        {
            return;
        }

        var heading = Ui.Centered(Ui.Muted(title, "caption-text"));
        var group = Ui.WrappingRow(6, centersLines: true);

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
    private void AddWordGroup(Gtk.Box column, IReadOnlyList<string> words)
    {
        if (words.Count == 0)
        {
            return;
        }

        var heading = Ui.Centered(Ui.Muted("New words", "caption-text"));
        var group = Ui.WrappingRow(18, centersLines: true);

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
