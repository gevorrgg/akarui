using Akarui.Windows.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace Akarui.Windows.Views;

/// <summary>Recent confusions come from real answers, not a local list of similar-looking signs.</summary>
public sealed partial class ExercisesView
{
    private async Task PinDifficultAsync(string quickId)
    {
        try
        {
            var library = await App.Engine.SendAsync<PracticeLibrary>("quick.list");
            var draft = new PracticePins(library);
            if (draft.Available.FirstOrDefault(choice => choice.Id == quickId) is { } difficult)
            {
                if (await ChooseShortcutAsync(draft) is not int slot)
                {
                    return;
                }

                draft.Replace(slot, difficult);
                await App.Engine.SendAsync("quick.save", new { ids = draft.Ids });
            }

            Navigator.ShowToast("Collection pinned to Quick Practice.");
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("Could not pin Difficult Cards", error);
        }
    }

    private async Task<int?> ChooseShortcutAsync(PracticePins draft)
    {
        var choice = new ComboBox
        {
            Header = "Which shortcut should it replace?",
            ItemsSource = draft.Pinned.Select(pin => pin.Name).ToArray(),
            SelectedIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var dialog = new ContentDialog
        {
            Title = "Pin Difficult Cards",
            Content = choice,
            PrimaryButtonText = "Done",
            CloseButtonText = "Cancel",
            XamlRoot = Navigator.XamlRoot,
            RequestedTheme = Theme.ElementTheme,
        }.OpeningSmoothly(Theme.UsesAnimations);

        return await dialog.ShowAsync() == ContentDialogResult.Primary ? choice.SelectedIndex : null;
    }

    private StackPanel ConfusedPairs()
    {
        var rows = Ui.Column(10, Ui.Heading("Often confused", Theme));
        foreach (var pair in repeats.Confused)
        {
            var symbols = Ui.Japanese(string.Join("   ", pair.Symbols), Theme, 30);
            var count = Ui.Muted($"{pair.Count} mix-ups", Theme);
            var compare = Ui.QuietButton("Compare", async (_, _) => await CompareAsync(pair));
            rows.Children.Add(Ui.Row(14, symbols, count, compare));
        }

        return rows;
    }

    private async Task CompareAsync(ConfusedPair pair)
    {
        try
        {
            var cards = await Task.WhenAll(pair.Symbols.Select(symbol =>
                App.Engine.SendAsync<CharacterDetail>("character", new { symbol })));
            var first = ComparisonCard(cards[0], pair.Labels[0], pair.Sounds[0]);
            var second = ComparisonCard(cards[1], pair.Labels[1], pair.Sounds[1]);
            var board = new Grid { ColumnSpacing = 16 };
            board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(second, 1);
            board.Children.Add(first);
            board.Children.Add(second);
            var practice = Ui.PrimaryButton("Practice this pair", (_, _) => Navigator.StartSession(focus: new SessionFocus(Compare: pair.Symbols)));
            practice.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Push(SubPage("Compare", Ui.Column(18, board, practice)));
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("These cards could not be opened", error);
        }
    }

    /// <summary>Edits in a comparison detail must be visible on returning to the collection.</summary>
    private async Task OpenComparisonCharacterAsync(string symbol)
    {
        await Navigator.OpenCharacterAsync(symbol);
        if (difficultCards is not null)
        {
            await difficultCards.RefreshAsync();
        }
    }

    private StackPanel ComparisonCard(CharacterDetail detail, string label, string sound)
    {
        var symbol = detail.Card.Symbol;
        var card = Ui.QuietButton(symbol, async (_, _) => await OpenComparisonCharacterAsync(symbol));
        card.Content = Ui.Japanese(symbol, Theme, 48);
        card.HorizontalAlignment = HorizontalAlignment.Center;
        var speaker = CharacterCardView.SpeakerButton(sound, $"Play {symbol}", App);
        speaker.HorizontalAlignment = HorizontalAlignment.Center;
        var content = Ui.Column(8, card, Ui.Centered(Ui.Text(label, Theme)), speaker);
        var strokes = detail.Strokes;
        if (strokes.Paths.Count == 0)
        {
            return content;
        }

        var canvas = new StrokeCanvas(Theme, 140) { HorizontalAlignment = HorizontalAlignment.Center };
        var paths = new List<ShapePath>();
        var lengths = new List<double>();
        for (var index = 0; index < strokes.Paths.Count; index++)
        {
            paths.Add(canvas.AddStroke(strokes.Paths[index], Theme.Ink));
            lengths.Add(StrokeCanvas.MeasureLength(strokes.Points[index]));
        }

        content.Children.Add(canvas);
        var replay = Ui.TextButton("Stroke order", async (_, _) => await StrokeCanvas.AnimateStrokesAsync(paths, lengths, Theme.UsesAnimations, CancellationToken.None));
        content.Children.Add(Ui.Centered(replay));

        return content;
    }
}
