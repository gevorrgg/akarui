using System.Globalization;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Views;

/// <summary>
/// The page of difficult cards: those marked "Repeat more often", to practise now or to unmark, and
/// those the learner often misses, which the app suggests but never marks by itself.
/// </summary>
public sealed partial class ExercisesView
{
    /// <summary>The row of the list that opens the page, with the number of marked cards.</summary>
    private StackPanel DifficultCardsSection()
    {
        var markedCount = ListRow.Detail(repeats.PracticeSymbols.Count.ToString(CultureInfo.CurrentCulture), Theme);
        var row = ListRow.Create(Theme, "Difficult cards", "Marked, often missed and confused pairs", ExerciseIcons.DifficultCards(), [markedCount], () => stack.Push(CreateDifficultCardsPage()));

        return ExerciseRows.Section(Theme, null, [row], null);
    }

    private FrameworkElement CreateDifficultCardsPage()
    {
        var column = Ui.Column(24);
        FillDifficultCards(column);

        return SubPage("Difficult cards", column);
    }

    private void FillDifficultCards(StackPanel column)
    {
        column.Children.Clear();
        var practice = Ui.PrimaryButton($"Practice all ({repeats.PracticeSymbols.Count})", (_, _) =>
            Navigator.StartSession(focus: new SessionFocus(QuickId: "difficult")));
        practice.IsEnabled = repeats.PracticeSymbols.Count > 0;
        var pin = Ui.TextButton("Pin to Quick Practice", async (_, _) => await PinDifficultAsync());
        column.Children.Add(Ui.Row(8, practice, pin));

        if (repeats.Confused.Count > 0)
        {
            column.Children.Add(ConfusedPairs());
        }

        column.Children.Add(MarkedCardsSection(column));
        column.Children.Add(OftenMissedSection(column));
    }

    private StackPanel MarkedCardsSection(StackPanel page)
    {
        if (repeats.Marked.Count == 0)
        {
            return Ui.Column(8, ListGroup.Heading("Repeat more often", Theme), ExerciseRows.Note(Theme, "No cards yet. Open a character you have met and switch on “Repeat more often”."));
        }

        var markedSymbols = repeats.Marked.Select(card => card.Symbol).ToList();
        var practiseRow = ExerciseRows.LaunchRow(Theme, ExerciseIcons.DifficultCards(), "Practise these now", "A session of only these cards", null, () => Navigator.StartSession(markedSymbols));
        var cardRows = repeats.Marked.Select(card => DifficultCardRow(page, card, "Remove", isMarked: true));

        return ExerciseRows.Section(Theme, "Repeat more often", [practiseRow, .. cardRows], "These cards come back about twice as often.");
    }

    private StackPanel OftenMissedSection(StackPanel page)
    {
        if (repeats.Suggested.Count == 0)
        {
            return Ui.Column(8, ListGroup.Heading("You often miss these", Theme), ExerciseRows.Note(Theme, "Nothing here right now."));
        }

        var cardRows = repeats.Suggested.Select(card => (UIElement)DifficultCardRow(page, card, "Repeat more often", isMarked: false));

        return ExerciseRows.Section(Theme, "You often miss these", cardRows, null);
    }

    /// <summary>One card: clicked, it opens; the button at its end marks or unmarks it.</summary>
    private Grid DifficultCardRow(StackPanel page, DifficultCard card, string buttonLabel, bool isMarked)
    {
        var symbol = Ui.Japanese(card.Symbol, Theme, 30);
        var row = ListRow.Create(Theme, card.Meaning, card.MissText, symbol, [], () => _ = OpenCardAsync(page, card.Symbol), showsChevron: false);
        var markButton = Ui.TextButton(buttonLabel, async (_, _) => await RepeatMoreOftenAsync(page, card.Symbol, !isMarked));
        AutomationProperties.SetName(markButton, $"{buttonLabel}: {card.Symbol}");

        return ExerciseRows.WithButtonsAtTheEnd(row, markButton);
    }

    /// <summary>Opens the character; its own switch may have marked or unmarked it, so the lists are read again.</summary>
    private async Task OpenCardAsync(StackPanel page, string symbol)
    {
        await Navigator.OpenCharacterAsync(symbol);
        await RefreshDifficultCardsAsync(page);
    }

    private async Task RefreshDifficultCardsAsync(StackPanel page)
    {
        repeats = await App.Engine.SendAsync<RepeatsState>("repeats");
        homeIsStale = true;
        FillDifficultCards(page);
    }

    private async Task RepeatMoreOftenAsync(StackPanel page, string symbol, bool isRepeated)
    {
        try
        {
            await App.Engine.SendAsync("character.repeat-often", new { symbol, isRepeated });
            await RefreshDifficultCardsAsync(page);
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync($"The mark on {symbol} could not be changed", error);
        }
    }
}
