using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>Match each item on the left with its partner on the right.</summary>
public sealed class PairingView : QuestionView
{
    private readonly PairingQuestion question;
    private readonly Dictionary<string, Pair> pairsById;
    private readonly Dictionary<string, Gtk.Button> leftButtons = [];
    private readonly Dictionary<string, Gtk.Button> rightButtons = [];
    private readonly PairingSelections selections;
    private readonly List<Gtk.Button> rejectedButtons = [];
    private readonly Gtk.Grid board = Gtk.Grid.New();
    private (string Side, string Id)? selected;

    public PairingView(QuestionContext context) : base(context)
    {
        question = (PairingQuestion)context.Question;
        selections = new PairingSelections(context.Step.IsExam);
        pairsById = question.Pairs.ToDictionary(pair => pair.Id);

        // Equal columns give long labels room to wrap. Both buttons grow with the taller label.
        board.SetColumnHomogeneous(true);
        board.SetColumnSpacing(14);
        board.SetRowSpacing(10);
        board.SetHexpand(true);

        for (var row = 0; row < question.LeftOrder.Count; row++)
        {
            var leftId = question.LeftOrder[row];
            var rightId = question.RightOrder[row];
            var left = CreateTile(CreateLeftContent(leftId, question.ShowsReadings), "left", leftId);
            var right = CreateTile(CreateRightContent(rightId), "right", rightId);
            leftButtons[leftId] = left;
            rightButtons[rightId] = right;
            board.Attach(left, 0, row, 1, 1);
            board.Attach(right, 1, row, 1, 1);
        }

        Widget.Append(board);
    }

    private Gtk.Widget CreateLeftContent(string id, bool showsReadings)
    {
        var left = pairsById[id].Left;

        if (question.LeftIsMarkup)
        {
            var segments = FuriganaMarkup.Parse(left);

            if (showsReadings && segments.Any(segment => segment.Reading is not null))
            {
                return Furigana.Create(segments, Theme, Ui.TitleSize, wraps: true);
            }

            // Even unannotated words like ビューティフル come through the markup exercise.
            // A normal Japanese label can wrap inside the word, unlike a single ruby segment.
            left = string.Concat(segments.Select(segment => segment.Text));
        }

        var size = question.LeftIsMarkup ? Ui.TitleSize : Ui.HeadlineSize;

        return TileLabel(Ui.Japanese(left, Theme, size));
    }

    private Gtk.Label CreateRightContent(string id)
    {
        var right = pairsById[id].Right;
        var text = question.RightIsJapanese ? Ui.Japanese(right, Theme, Ui.TitleSize) : Ui.Text(right, "body-large");

        return TileLabel(text);
    }

    // Centre the text within the whole tile. Centring a wrapping label itself can squeeze
    // even a two-letter sound down to its minimum width, inserting a hyphen between letters.
    private static Gtk.Label TileLabel(Gtk.Label label)
    {
        label.SetHalign(Gtk.Align.Fill);
        label.SetXalign(0.5f);
        label.SetJustify(Gtk.Justification.Center);

        return label;
    }

    private Gtk.Button CreateTile(Gtk.Widget content, string side, string id)
    {
        var button = Gtk.Button.New();
        button.SetHexpand(true);
        button.SetChild(content);
        button.AddCssClass("option");
        button.SetSizeRequest(-1, 66);
        button.SetTooltipText(DescribeTile(side, id));
        button.OnClicked += async (_, _) => await ChooseAsync(side, id);

        return button;
    }

    /// <summary>The tile's text for screen readers, without the furigana markup.</summary>
    private string DescribeTile(string side, string id)
    {
        var pair = pairsById[id];

        if (side == "right")
        {
            return pair.Right;
        }

        var segments = FuriganaMarkup.Parse(pair.Left);
        var segmentTexts = segments.Select(segment => segment.Text);

        return string.Concat(segmentTexts);
    }

    private static void Paint(Gtk.Button button, string state)
    {
        button.RemoveCssClass("chosen");
        button.RemoveCssClass("right");
        button.RemoveCssClass("wrong");

        if (state != "")
        {
            button.AddCssClass(state);
        }
    }

    private async Task ChooseAsync(string side, string id)
    {
        var isUnavailable = IsAnswered || selections.IsUsed(side, id);

        if (isUnavailable)
        {
            return;
        }

        ClearRejection();
        var isFirstOfPair = selected is null || selected.Value.Side == side;

        if (isFirstOfPair)
        {
            Select(side, id);

            return;
        }

        var previous = selected!.Value;
        Unselect();

        var leftId = side == "left" ? id : previous.Id;
        var rightId = side == "right" ? id : previous.Id;

        if (!selections.TryPair(leftId, rightId, pairsById[rightId].Right))
        {
            Reject(leftButtons[leftId], rightButtons[rightId]);

            return;
        }

        if (Context.Step.IsExam)
        {
            // Do not reveal whether the selection was right while there are tiles left.
            leftButtons[leftId].SetSensitive(false);
            rightButtons[rightId].SetSensitive(false);
        }
        else
        {
            Paint(leftButtons[leftId], "right");
            Paint(rightButtons[rightId], "right");
        }

        if (selections.Count == question.Pairs.Count)
        {
            await SubmitAsync(selections.Answer());
        }
    }

    private Gtk.Button ButtonOf(string side, string id) => side == "left" ? leftButtons[id] : rightButtons[id];

    private void Select(string side, string id)
    {
        Unselect();
        selected = (side, id);
        Paint(ButtonOf(side, id), "chosen");
    }

    private void Unselect()
    {
        if (selected is (string side, string id))
        {
            Paint(ButtonOf(side, id), "");
        }

        selected = null;
    }

    private void Reject(params Gtk.Button[] buttons)
    {
        foreach (var button in buttons)
        {
            Paint(button, "wrong");
            rejectedButtons.Add(button);
        }
    }

    private void ClearRejection()
    {
        foreach (var button in rejectedButtons)
        {
            Paint(button, "");
        }

        rejectedButtons.Clear();
    }

    public override void ShowResult(Feedback feedback)
    {
        ClearRejection();

        foreach (var id in question.LeftOrder)
        {
            var button = leftButtons[id];
            button.SetSensitive(true);
            button.SetCanTarget(false);
            button.SetChild(CreateLeftContent(id, showsReadings: true));
            Paint(button, "right");
        }

        // Each partner moves next to its pair, so the result reads row by row.
        foreach (var button in rightButtons.Values)
        {
            board.Remove(button);
        }

        for (var row = 0; row < question.LeftOrder.Count; row++)
        {
            var button = rightButtons[question.LeftOrder[row]];
            button.SetSensitive(true);
            button.SetCanTarget(false);
            Paint(button, "right");
            board.Attach(button, 1, row, 1, 1);
        }
    }
}
