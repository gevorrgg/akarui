using System.Text.Json;
using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

internal static class RowNames
{
    public static string Of(string row)
    {
        return row switch
        {
            "meaning" => "Meaning",
            "on" => "On’yomi",
            "kun" => "Kun’yomi",
            _ => row,
        };
    }
}

/// <summary>Recall the card, turn it over, and say honestly which rows were remembered.</summary>
public sealed class CardRecallView : QuestionView
{
    private readonly CardRecallQuestion question;
    private readonly HashSet<string> rememberedRows;
    private Gtk.Button? turnButton;
    private bool isTurned;

    public CardRecallView(QuestionContext context) : base(context)
    {
        question = (CardRecallQuestion)context.Question;
        rememberedRows = [.. question.Rows];
        ShowFront();
    }

    private void ShowFront()
    {
        turnButton = Ui.PrimaryButton("Turn the card", ShowBack);
        turnButton.SetTooltipText("Turn the card (Space)");
        Widget.SetSpacing((int)(Theme.Gap * 1.5));
        Widget.Append(PromptView.BigCharacter(question.Symbol, Theme));
        Widget.Append(turnButton);
    }

    public override void FocusFirstControl() => turnButton?.GrabFocus();

    private void ShowBack()
    {
        isTurned = true;
        Ui.RemoveAllChildren(Widget);
        Widget.Append(CreateCard());
        Widget.Append(Ui.Centered(Ui.Muted("Leave selected what you remembered.")));

        var chips = Ui.Row(8);
        chips.SetHalign(Gtk.Align.Center);

        foreach (var row in question.Rows)
        {
            var chip = Gtk.ToggleButton.NewWithLabel(RowNames.Of(row));
            chip.SetActive(true);
            chip.AddCssClass("pill");
            chip.AddCssClass("rating");
            chip.OnToggled += (_, _) => ToggleRow(row, chip.GetActive());
            chips.Append(chip);
        }

        Widget.Append(chips);

        var doneButton = Ui.PrimaryButton("Done", async () => await SubmitRememberedRowsAsync());
        Widget.Append(doneButton);
        doneButton.GrabFocus();
    }

    private Gtk.Widget CreateCard()
    {
        var card = Context.FindCard(question.Symbol);

        if (card is null)
        {
            return PromptView.BigCharacter(question.Symbol, Theme);
        }

        return CharacterCardView.Create(card, App);
    }

    private void ToggleRow(string row, bool isRemembered)
    {
        if (isRemembered)
        {
            rememberedRows.Add(row);
        }
        else
        {
            rememberedRows.Remove(row);
        }
    }

    private async Task SubmitRememberedRowsAsync()
    {
        var answer = question.Rows.ToDictionary(row => row, rememberedRows.Contains);
        await SubmitAsync(Answers.CardRecall(answer));
    }

    public override void ShowResult(Feedback feedback)
    {
        Ui.RemoveAllChildren(Widget);
        Widget.Append(CreateCard());
    }

    public override bool HandleKey(uint key)
    {
        var isSpace = key == Gdk.Constants.KEY_space;

        if (isSpace && !isTurned && !IsAnswered)
        {
            ShowBack();

            return true;
        }

        return false;
    }
}

/// <summary>One row of the card may be wrong. Which one, or is everything right?</summary>
public sealed class ProofreadingView : QuestionView
{
    private const string NothingIsWrong = "none";

    private readonly ProofreadingQuestion question;
    private readonly List<(string Value, Gtk.Button Button, Gtk.Box Content)> rowButtons = [];
    private string? givenAnswer;

    public ProofreadingView(QuestionContext context) : base(context)
    {
        question = (ProofreadingQuestion)context.Question;
        Widget.SetSpacing(10);
        Widget.Append(PromptView.BigCharacter(question.Symbol, Theme));
        var number = 1;

        foreach (var row in question.Rows)
        {
            var label = Ui.Muted(RowNames.Of(row.Row), "caption-text");
            var isMeaning = row.Row == "meaning";
            Gtk.Label text = isMeaning ? Ui.Text(row.Text, "body-large") : Ui.Japanese(row.Text, Theme, Ui.TitleSize);
            text.SetXalign(0);
            AddButton(Ui.Column(2, label, text), row.Row, number);
            number++;
        }

        AddButton(Ui.Column(0, Ui.Text("Everything is right", "body-large")), NothingIsWrong, number);
    }

    private void AddButton(Gtk.Box content, string value, int number)
    {
        var button = Gtk.Button.New();
        button.SetChild(content);
        button.AddCssClass("option");
        button.SetTooltipText($"Key {number}");
        button.OnClicked += async (_, _) => await ChooseAsync(value);
        rowButtons.Add((value, button, content));
        Widget.Append(button);
    }

    private async Task ChooseAsync(string value)
    {
        if (IsAnswered)
        {
            return;
        }

        givenAnswer = value;
        await SubmitAsync(Answers.Proofreading(value));
    }

    public override void ShowResult(Feedback feedback)
    {
        var solution = question.FalseRow ?? NothingIsWrong;

        foreach (var (value, button, content) in rowButtons)
        {
            var isSolution = value == solution;
            var isGivenAnswer = value == givenAnswer;
            button.SetCanTarget(false);

            if (isSolution)
            {
                button.AddCssClass("right");
            }
            else if (isGivenAnswer)
            {
                button.AddCssClass("wrong");
            }
            else
            {
                button.AddCssClass("dimmed");
            }

            var isWrongRow = value == question.FalseRow;

            if (isWrongRow)
            {
                content.Append(Ui.Muted($"Should be {question.CorrectText}", "caption-text"));
            }
        }
    }

    public override bool HandleKey(uint key)
    {
        var index = ReadNumberKey(key);
        var isOption = index is int optionIndex && optionIndex < rowButtons.Count;

        if (isOption && !IsAnswered)
        {
            _ = ChooseAsync(rowButtons[index!.Value].Value);

            return true;
        }

        return false;
    }
}

/// <summary>Write the kanji. A study phase may come first, in which the model is shown.</summary>
public sealed class DrawingView : QuestionView
{
    private readonly DrawingQuestion question;
    private readonly Gtk.Box padArea = Ui.Column(0);
    private DrawingPad? pad;
    private CancellationTokenSource? studyTime;

    public DrawingView(QuestionContext context) : base(context)
    {
        question = (DrawingQuestion)context.Question;
        Widget.Append(PromptView.Create(question.Prompt, context));
        Widget.Append(padArea);
        _ = BeginAsync();
    }

    private async Task BeginAsync()
    {
        if (question.StudyMilliseconds is int studyMilliseconds)
        {
            ShowModelForStudy();
            studyTime = new CancellationTokenSource();

            try
            {
                await Task.Delay(studyMilliseconds, studyTime.Token);
            }
            catch (TaskCanceledException)
            {
                // The learner covered it sooner.
            }
        }

        if (!IsAnswered)
        {
            await ShowPadAsync();
        }
    }

    private void ShowModelForStudy()
    {
        var strokes = Context.FindStrokes(question.Symbol);
        var canvas = new StrokeCanvas(Theme.CanvasSize);
        var modelStrokes = new List<ModelStroke>();

        if (strokes is not null)
        {
            canvas.AddGrid(Theme);

            for (var index = 0; index < strokes.Paths.Count; index++)
            {
                modelStrokes.Add(canvas.AddStroke(strokes.Paths[index], strokes.Points[index], Theme.Ink));
            }
        }

        var coverButton = Ui.QuietButton("Cover it now", () => studyTime?.Cancel());
        coverButton.SetHalign(Gtk.Align.Center);
        Ui.RemoveAllChildren(padArea);
        padArea.Append(Ui.Column(10, canvas.Area, coverButton));
        _ = canvas.AnimateStrokesAsync(modelStrokes, Theme.UsesAnimations, CancellationToken.None);
    }

    private async Task ShowPadAsync()
    {
        var drawing = await App.Engine.SendAsync<DrawingState>("drawing.start");
        pad = new DrawingPad(App, drawing, isLocked: false, onFinished: SubmitDrawingAsync);
        Ui.RemoveAllChildren(padArea);
        padArea.Append(pad.Widget);
    }

    private async Task SubmitDrawingAsync(JsonElement judgedDrawing)
    {
        await SubmitAsync(Answers.Drawing(judgedDrawing));
    }

    public override void Stop() => studyTime?.Cancel();

    public override void ShowResult(Feedback feedback)
    {
        if (pad is null)
        {
            studyTime?.Cancel();

            return;
        }

        pad.Lock();
    }
}

/// <summary>The kanji is drawn with one stroke out of order. Which one?</summary>
public sealed class StrokeOrderView : QuestionView
{
    /// <summary>How far from a stroke a tap still counts, in the 109 box: wide, for fingers.</summary>
    private const double TapDistance = 7;

    private readonly StrokeOrderQuestion question;
    private readonly StrokePresentation? strokes;
    private readonly StrokeCanvas canvas;
    private readonly List<ModelStroke> modelStrokes = [];
    private readonly Gtk.Button replayButton;
    private CancellationTokenSource? animation;

    public StrokeOrderView(QuestionContext context) : base(context)
    {
        question = (StrokeOrderQuestion)context.Question;
        strokes = context.FindStrokes(question.Symbol);
        canvas = new StrokeCanvas(Theme.CanvasSize);
        canvas.Area.SetTooltipText("Tap the stroke that is out of order");
        canvas.AddGrid(Theme);

        if (strokes is not null)
        {
            for (var index = 0; index < strokes.Paths.Count; index++)
            {
                modelStrokes.Add(canvas.AddStroke(strokes.Paths[index], strokes.Points[index], Theme.Ink));
            }
        }

        var click = Gtk.GestureClick.New();
        click.OnReleased += async (_, args) => await ChooseStrokeAtAsync(args.X, args.Y);
        canvas.Area.AddController(click);

        var frame = Ui.Column(0, canvas.Area);
        frame.AddCssClass("surface");
        frame.SetHalign(Gtk.Align.Center);

        replayButton = Ui.ToolButton(Ui.Icons.Play, "Play again", () => _ = PlayAsync());
        replayButton.SetHalign(Gtk.Align.Center);
        Widget.SetSpacing(12);
        Widget.Append(frame);
        Widget.Append(replayButton);
        _ = PlayAsync();
    }

    private async Task ChooseStrokeAtAsync(double x, double y)
    {
        if (IsAnswered || strokes is null)
        {
            return;
        }

        var tapPoint = new StrokePoint(x / canvas.DrawingScale, y / canvas.DrawingScale);
        var nearestStroke = FindNearestStroke(tapPoint);

        if (nearestStroke is int strokeIndex)
        {
            await SubmitAsync(Answers.StrokeOrder(strokeIndex));
        }
    }

    /// <summary>The stroke that passes closest to the point, if any passes close enough.</summary>
    private int? FindNearestStroke(StrokePoint tapPoint)
    {
        int? nearestIndex = null;
        var nearestDistance = TapDistance;

        for (var strokeIndex = 0; strokeIndex < strokes!.Points.Count; strokeIndex++)
        {
            var distance = MeasureDistanceToStroke(tapPoint, strokes.Points[strokeIndex]);

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestIndex = strokeIndex;
            }
        }

        return nearestIndex;
    }

    private static double MeasureDistanceToStroke(StrokePoint point, IReadOnlyList<StrokePoint> strokePoints)
    {
        var shortest = double.MaxValue;

        for (var index = 1; index < strokePoints.Count; index++)
        {
            var distance = MeasureDistanceToSegment(point, strokePoints[index - 1], strokePoints[index]);
            shortest = Math.Min(shortest, distance);
        }

        return shortest;
    }

    private static double MeasureDistanceToSegment(StrokePoint point, StrokePoint start, StrokePoint end)
    {
        var segmentX = end.X - start.X;
        var segmentY = end.Y - start.Y;
        var segmentLengthSquared = (segmentX * segmentX) + (segmentY * segmentY);
        var isPoint = segmentLengthSquared == 0;
        var share = isPoint ? 0 : (((point.X - start.X) * segmentX) + ((point.Y - start.Y) * segmentY)) / segmentLengthSquared;
        var clampedShare = Math.Clamp(share, 0, 1);
        var closestX = start.X + (clampedShare * segmentX);
        var closestY = start.Y + (clampedShare * segmentY);

        return Math.Sqrt(Math.Pow(point.X - closestX, 2) + Math.Pow(point.Y - closestY, 2));
    }

    /// <summary>Plays the strokes in the shown (wrong) order, or after the answer in the right one.</summary>
    private async Task PlayAsync()
    {
        if (strokes is null)
        {
            return;
        }

        animation?.Cancel();
        var cancellation = new CancellationTokenSource();
        animation = cancellation;

        var order = IsAnswered ? Enumerable.Range(0, strokes.Paths.Count).ToList() : question.ShownOrder.ToList();
        var strokesInOrder = order.Select(index => modelStrokes[index]).ToList();
        await canvas.AnimateStrokesAsync(strokesInOrder, Theme.UsesAnimations, cancellation.Token);
    }

    public override void Stop() => animation?.Cancel();

    public override void ShowResult(Feedback feedback)
    {
        foreach (var swappedStroke in question.SwappedStrokes)
        {
            modelStrokes[swappedStroke].Color = Theme.Accent;
        }

        var content = Adw.ButtonContent.New();
        content.SetIconName(Ui.Icons.Play);
        content.SetLabel("Play the right order");
        replayButton.SetChild(content);
        _ = PlayAsync();
    }
}
