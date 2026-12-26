using System.Text.Json;
using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>Write the kanji. A study phase may come first, in which the model is shown.</summary>
public sealed class DrawingView : QuestionView
{
    private readonly DrawingQuestion question;
    private readonly Gtk.Box padArea = Ui.Column(0);
    private DrawingPad? pad;
    private CancellationTokenSource? studyTime;
    private bool hasLeft;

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

        if (!hasLeft && !IsAnswered)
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
        if (hasLeft || IsAnswered)
        {
            return;
        }

        pad = new DrawingPad(App, drawing, isLocked: false, onFinished: SubmitDrawingAsync);
        Ui.RemoveAllChildren(padArea);
        padArea.Append(pad.Widget);
    }

    private async Task SubmitDrawingAsync(JsonElement judgedDrawing)
    {
        await SubmitAsync(Answers.Drawing(judgedDrawing));
    }

    public override void Stop()
    {
        hasLeft = true;
        studyTime?.Cancel();
    }

    public override void ShowResult(Feedback feedback)
    {
        if (pad is null)
        {
            studyTime?.Cancel();

            return;
        }

        pad.ShowResult(feedback.IsPassed);
    }
}
