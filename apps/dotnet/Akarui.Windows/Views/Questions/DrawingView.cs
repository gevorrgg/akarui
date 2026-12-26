using System.Text.Json;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace Akarui.Windows.Views.Questions;

/// <summary>Write the kanji. A study phase may come first, in which the model is shown.</summary>
public sealed class DrawingView : QuestionView
{
    private readonly DrawingQuestion question;
    private readonly ContentControl padArea = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private DrawingPad? pad;
    private CancellationTokenSource? studyTime;
    private bool hasLeft;

    public DrawingView(QuestionContext context) : base(context)
    {
        question = (DrawingQuestion)context.Question;
        Content = Ui.Column(Theme.Gap, PromptView.Create(question.Prompt, context), padArea);
        Loaded += async (_, _) => await BeginAsync();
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
        var canvas = new StrokeCanvas(Theme, Theme.CanvasSize) { HorizontalAlignment = HorizontalAlignment.Center };
        var paths = new List<ShapePath>();
        var lengths = new List<double>();

        if (strokes is not null)
        {
            canvas.AddGrid();

            for (var index = 0; index < strokes.Paths.Count; index++)
            {
                paths.Add(canvas.AddStroke(strokes.Paths[index], Theme.Ink));
                lengths.Add(StrokeCanvas.MeasureLength(strokes.Points[index]));
            }
        }

        var coverButton = Ui.QuietButton("Cover it now", (_, _) => studyTime?.Cancel());
        coverButton.HorizontalAlignment = HorizontalAlignment.Center;
        padArea.Content = Ui.Column(10, canvas, coverButton);
        _ = StrokeCanvas.AnimateStrokesAsync(paths, lengths, Theme.UsesAnimations, CancellationToken.None);
    }

    private async Task ShowPadAsync()
    {
        var drawing = await App.Engine.SendAsync<DrawingState>("drawing.start");
        if (hasLeft || IsAnswered)
        {
            return;
        }

        pad = new DrawingPad(App, drawing, isLocked: false, onFinished: SubmitDrawingAsync);
        padArea.Content = pad;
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
