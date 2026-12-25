using System.Text.Json;
using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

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
        var nearestStroke = StrokeGeometry.NearestStroke(tapPoint, strokes.Points, TapDistance);

        if (nearestStroke is int strokeIndex)
        {
            await SubmitAsync(Answers.StrokeOrder(strokeIndex));
        }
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
            modelStrokes[swappedStroke].Color = feedback.IsPassed ? Theme.Good : Theme.Accent;
        }

        var content = Adw.ButtonContent.New();
        content.SetIconName(Ui.Icons.Play);
        content.SetLabel("Play the right order");
        replayButton.SetChild(content);
        _ = PlayAsync();
    }
}
