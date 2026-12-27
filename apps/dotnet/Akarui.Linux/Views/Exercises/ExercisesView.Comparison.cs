using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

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

    private Task<int?> ChooseShortcutAsync(PracticePins draft)
    {
        var choice = Gtk.DropDown.NewFromStrings(draft.Pinned.Select(pin => pin.Name).ToArray());
        var dialog = Adw.AlertDialog.New("Pin Difficult Cards", "Which shortcut should it replace?");
        dialog.SetExtraChild(choice);
        dialog.AddResponse("cancel", "Cancel");
        dialog.AddResponse("done", "Done");
        dialog.SetResponseAppearance("done", Adw.ResponseAppearance.Suggested);
        dialog.SetCloseResponse("cancel");
        var answer = new TaskCompletionSource<int?>();
        dialog.OnResponse += (_, args) => answer.TrySetResult(args.Response == "done" ? (int)choice.GetSelected() : null);
        dialog.Present(Navigator.Window);

        return answer.Task;
    }

    private Gtk.Box ConfusedPairs()
    {
        var rows = Ui.Column(10, Ui.Heading("Often confused"));
        foreach (var pair in repeats.Confused)
        {
            var symbols = Ui.Japanese(string.Join("   ", pair.Symbols), Theme, 30);
            var count = Ui.Muted($"{pair.Count} mix-ups");
            var compare = Ui.QuietButton("Compare", async () => await CompareAsync(pair));
            rows.Append(Ui.Row(14, symbols, count, compare));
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
            var board = Ui.Row(16, first, second);
            board.SetHomogeneous(true);
            var practice = Ui.PrimaryButton("Practice this pair", () => Navigator.StartSession(focus: new SessionFocus(Compare: pair.Symbols)));
            practice.SetHalign(Gtk.Align.Center);
            navigation.Push(SubPage("Compare", Ui.Column(18, board, practice)));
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

    private Gtk.Box ComparisonCard(CharacterDetail detail, string label, string sound)
    {
        var symbol = detail.Card.Symbol;
        var card = Ui.QuietButton(symbol, async () => await OpenComparisonCharacterAsync(symbol));
        card.SetChild(Ui.Japanese(symbol, Theme, 48));
        card.SetHalign(Gtk.Align.Center);
        var speaker = CharacterCardView.SpeakerButton(sound, $"Play {symbol}", App);
        speaker.SetHalign(Gtk.Align.Center);
        var content = Ui.Column(8, card, Ui.Centered(Ui.Text(label)), speaker);
        var strokes = detail.Strokes;
        if (strokes.Paths.Count == 0)
        {
            return content;
        }

        var canvas = new StrokeCanvas(140);
        var paths = new List<ModelStroke>();
        for (var index = 0; index < strokes.Paths.Count; index++)
        {
            paths.Add(canvas.AddStroke(strokes.Paths[index], strokes.Points[index], Theme.Ink));
        }

        canvas.Area.SetHalign(Gtk.Align.Center);
        content.Append(canvas.Area);
        var replay = Ui.TextButton("Stroke order", async () => await canvas.AnimateStrokesAsync(paths, Theme.UsesAnimations, CancellationToken.None));
        replay.SetHalign(Gtk.Align.Center);
        content.Append(replay);

        return content;
    }
}
