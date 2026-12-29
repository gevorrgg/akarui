using Akarui.Windows.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Views;

/// <summary>Manual flags, frequent misses and confused pairs remain separate, for words and characters.</summary>
public sealed partial class ExercisesView
{
    private CollectionPanel? difficultCards;

    private StackPanel DifficultCardsSection()
    {
        const string title = "Difficult Cards";
        const string subtitle = "Characters and words · Marked by you, frequently missed and often confused";
        var row = ListRow.Create(Theme, title, subtitle, ExerciseIcons.DifficultCards(Theme), [],
            () => stack.Push(CreateDifficultCardsPage()));
        return ExerciseRows.Section(Theme, null, [row], null);
    }

    private FrameworkElement CreateDifficultCardsPage()
    {
        homeIsStale = true;
        difficultCards = new CollectionPanel(App, Navigator,
            () => repeats.Confused.Count > 0 ? ConfusedPairs() : Ui.Column(0), PinDifficultAsync);
        return SubPage("Difficult Cards", difficultCards.Widget);
    }
}
