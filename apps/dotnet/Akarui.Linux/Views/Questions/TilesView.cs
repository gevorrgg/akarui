using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>Build the answer from tiles, such as the parts of a kanji or the kana of a reading.</summary>
public sealed class TilesView : QuestionView
{
    private readonly TilesQuestion question;
    private readonly List<int> chosenIndexes = [];
    private readonly Gtk.FlowBox slots = Ui.WrappingRow(8, centersLines: true);
    private readonly Gtk.FlowBox supply = Ui.WrappingRow(8, centersLines: true);
    private readonly Gtk.Button checkButton;
    private bool isShownAsRight;

    public TilesView(QuestionContext context) : base(context)
    {
        question = (TilesQuestion)context.Question;
        checkButton = Ui.PrimaryButton("Check", async () => await CheckAsync());
        Redraw();

        Widget.SetSpacing((int)(Theme.Gap * 1.5));
        Widget.Append(PromptView.Create(question.Prompt, context));
        Widget.Append(CenteredTiles(slots));
        Widget.Append(CenteredTiles(supply));
        Widget.Append(checkButton);
    }

    /// <summary>Constrain each line to its natural width without forcing a long word off the screen.
    /// The flow box fills the clamp and can wrap safely when the window narrows.</summary>
    private static Adw.Clamp CenteredTiles(Gtk.FlowBox tiles)
    {
        // FlowBox reports one cell as its natural width before the first allocation.
        var naturalWidth = 0;
        for (var cell = tiles.GetFirstChild(); cell is not null; cell = cell.GetNextSibling())
        {
            cell.Measure(Gtk.Orientation.Horizontal, -1, out _, out var width, out _, out _);
            naturalWidth += width + (naturalWidth == 0 ? 0 : 8);
        }
        var clamp = Adw.Clamp.New();
        clamp.SetMaximumSize(naturalWidth);
        clamp.SetTighteningThreshold(naturalWidth);
        clamp.SetChild(tiles);
        return clamp;
    }

    private bool IsFull => chosenIndexes.Count == question.Solution.Count;

    private void Redraw()
    {
        Ui.RemoveAllChildren(slots);

        for (var position = 0; position < question.Solution.Count; position++)
        {
            slots.Append(CreateSlot(position));
        }

        supply.RemoveAll();

        for (var tileIndex = 0; tileIndex < question.Tiles.Count; tileIndex++)
        {
            supply.Append(CreateSupplyTile(tileIndex));
        }

        checkButton.SetSensitive(IsFull);
    }

    private Gtk.Button CreateSlot(int position)
    {
        var isFilled = position < chosenIndexes.Count;
        var tile = isFilled ? question.Tiles[chosenIndexes[position]] : "";

        var slot = Gtk.Button.New();
        slot.SetChild(Ui.Japanese(tile, Theme, 34));
        slot.AddCssClass("option");
        slot.AddCssClass(isShownAsRight ? "right" : isFilled ? "chosen" : "flat");
        slot.SetSizeRequest(68, 68);
        slot.SetCanTarget(isFilled && !IsAnswered);
        slot.SetTooltipText(isFilled ? $"Remove {tile}" : "Empty");
        slot.OnClicked += (_, _) => RemoveAt(position);

        return slot;
    }

    private Gtk.Button CreateSupplyTile(int tileIndex)
    {
        var tile = question.Tiles[tileIndex];
        var content = Ui.Column(0, Ui.Centered(Ui.Japanese(tile, Theme, 30)));

        if (question.ShowsComponentNames)
        {
            content.Append(Ui.Centered(Ui.Muted(Context.FindComponentName(tile), "caption-text")));
        }

        var isUsed = chosenIndexes.Contains(tileIndex);
        var button = Gtk.Button.New();
        button.SetChild(content);
        button.AddCssClass("tile");
        button.SetSensitive(!isUsed && !IsFull);
        button.OnClicked += (_, _) => Add(tileIndex);

        return button;
    }

    private void Add(int tileIndex)
    {
        if (!IsFull && !IsAnswered)
        {
            chosenIndexes.Add(tileIndex);
            Redraw();
        }
    }

    private void RemoveAt(int position)
    {
        if (!IsAnswered && position < chosenIndexes.Count)
        {
            chosenIndexes.RemoveAt(position);
            Redraw();
        }
    }

    private async Task CheckAsync()
    {
        var tilesInOrder = chosenIndexes.Select(index => question.Tiles[index]);
        await SubmitAsync(Answers.Tiles(tilesInOrder));
    }

    public override void ShowResult(Feedback feedback)
    {
        isShownAsRight = feedback.IsPassed;
        Redraw();
        supply.SetVisible(false);
        checkButton.SetVisible(false);

        // The parts of a kanji are not in the panel below, which names the kanji itself.
        var missedTheParts = question.ShowsComponentNames && !feedback.IsPassed;

        if (missedTheParts)
        {
            Widget.Append(Ui.Centered(Ui.Japanese(string.Join(" + ", question.Solution), Theme, Ui.TitleSize)));
        }
    }
}
