using Akarui.Linux.Controls;

namespace Akarui.Linux.Views;

/// <summary>Manual flags, frequent misses and confused pairs remain separate, for words and characters.</summary>
public sealed partial class ExercisesView
{
    private CollectionPanel? difficultCards;

    private Gtk.Widget DifficultCardsSection()
    {
        const string title = "Difficult Cards";
        const string subtitle = "Characters and words · Marked by you, frequently missed and often confused";
        var row = Adw.ActionRow.New();
        row.SetTitle(title);
        row.SetSubtitle(subtitle);
        row.AddPrefix(ExerciseIcons.DifficultCards());
        row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));
        row.SetActivatable(true);
        row.OnActivated += (_, _) => navigation.Push(CreateDifficultCardsPage());

        var group = Adw.PreferencesGroup.New();
        group.Add(row);
        return group;
    }

    private Adw.NavigationPage CreateDifficultCardsPage()
    {
        homeIsStale = true;
        difficultCards = new CollectionPanel(App, Navigator,
            () => repeats.Confused.Count > 0 ? ConfusedPairs() : Ui.Column(0), PinDifficultAsync);
        return SubPage("Difficult Cards", difficultCards.Widget);
    }
}
