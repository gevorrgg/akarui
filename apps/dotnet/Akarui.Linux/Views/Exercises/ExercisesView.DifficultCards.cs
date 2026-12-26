using System.Globalization;
using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// The page of difficult cards: those marked "Repeat more often", to practise now or to unmark, and
/// those the learner often misses, which the app suggests but never marks by itself.
/// </summary>
public sealed partial class ExercisesView
{
    /// <summary>The row of the list that opens the page, with the number of marked cards.</summary>
    private Gtk.Widget DifficultCardsSection()
    {
        var row = Adw.ActionRow.New();
        row.SetTitle("Difficult cards");
        row.SetSubtitle("Marked, often missed and confused pairs");
        row.AddPrefix(ExerciseIcons.DifficultCards());
        var markedCount = Ui.Muted(repeats.PracticeSymbols.Count.ToString(CultureInfo.CurrentCulture), "numeric");
        row.AddSuffix(markedCount);
        row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));
        row.SetActivatable(true);
        row.OnActivated += (_, _) => navigation.Push(CreateDifficultCardsPage());

        var group = Adw.PreferencesGroup.New();
        group.Add(row);

        return group;
    }

    private Adw.NavigationPage CreateDifficultCardsPage()
    {
        var column = Ui.Column(24);
        FillDifficultCards(column);

        return SubPage("Difficult cards", column);
    }

    private void FillDifficultCards(Gtk.Box column)
    {
        Ui.RemoveAllChildren(column);
        var practice = Ui.PrimaryButton($"Practice all ({repeats.PracticeSymbols.Count})", () =>
            Navigator.StartSession(focus: new SessionFocus(QuickId: "difficult")));
        practice.SetSensitive(repeats.PracticeSymbols.Count > 0);
        var pin = Ui.TextButton("Pin to Quick Practice", async () => await PinDifficultAsync());
        column.Append(Ui.Row(8, practice, pin));

        if (repeats.Confused.Count > 0)
        {
            column.Append(ConfusedPairs());
        }

        column.Append(MarkedCardsSection(column));
        column.Append(OftenMissedSection(column));
    }

    private Gtk.Widget MarkedCardsSection(Gtk.Box page)
    {
        var group = ExerciseRows.Group("Repeat more often");

        if (repeats.Marked.Count == 0)
        {
            return ExerciseRows.Section(group, "No cards yet. Open a character you have met and switch on “Repeat more often”.");
        }

        var markedSymbols = repeats.Marked.Select(card => card.Symbol).ToList();
        group.Add(ExerciseRows.LaunchRow(ExerciseIcons.DifficultCards(), "Practise these now", "A session of only these cards", null, () => Navigator.StartSession(markedSymbols)));

        foreach (var card in repeats.Marked)
        {
            group.Add(DifficultCardRow(page, card, "Remove", isMarked: true));
        }

        return ExerciseRows.Section(group, "These cards come back about twice as often.");
    }

    private Gtk.Widget OftenMissedSection(Gtk.Box page)
    {
        var group = ExerciseRows.Group("You often miss these");

        if (repeats.Suggested.Count == 0)
        {
            return ExerciseRows.Section(group, "Nothing here right now.");
        }

        foreach (var card in repeats.Suggested)
        {
            group.Add(DifficultCardRow(page, card, "Repeat more often", isMarked: false));
        }

        return group;
    }

    /// <summary>One card: clicked, it opens; the button at its end marks or unmarks it.</summary>
    private Adw.ActionRow DifficultCardRow(Gtk.Box page, DifficultCard card, string buttonLabel, bool isMarked)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(card.Meaning));
        row.SetSubtitle(Ui.Escape(card.MissText));
        row.AddPrefix(Ui.Japanese(card.Symbol, Theme, 30));
        row.SetActivatable(true);
        row.OnActivated += (_, _) => _ = OpenCardAsync(page, card.Symbol);

        var markButton = Ui.TextButton(buttonLabel, async () => await RepeatMoreOftenAsync(page, card.Symbol, !isMarked));
        markButton.SetTooltipText($"{buttonLabel}: {card.Symbol}");
        markButton.SetValign(Gtk.Align.Center);
        row.AddSuffix(markButton);

        return row;
    }

    /// <summary>Opens the character; its own switch may have marked or unmarked it, so the lists are read again.</summary>
    private async Task OpenCardAsync(Gtk.Box page, string symbol)
    {
        await Navigator.OpenCharacterAsync(symbol);
        await RefreshDifficultCardsAsync(page);
    }

    private async Task RefreshDifficultCardsAsync(Gtk.Box page)
    {
        repeats = await App.Engine.SendAsync<RepeatsState>("repeats");
        homeIsStale = true;
        FillDifficultCards(page);
    }

    private async Task RepeatMoreOftenAsync(Gtk.Box page, string symbol, bool isRepeated)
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
