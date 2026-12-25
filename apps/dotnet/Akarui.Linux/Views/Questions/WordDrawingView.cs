using System.Text.Json;
using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>
/// "Write it in Japanese": an English word and a sentence with a gap for it. The learner draws the
/// word one kanji at a time; its kana already stands in place. The reading is shown on request.
/// </summary>
public sealed class WordDrawingView : QuestionView
{
    private readonly WordDrawingQuestion question;
    private readonly Gtk.Box wordRow = Ui.Row(4);
    private readonly Gtk.Box readingArea = Ui.Column(0);
    private readonly Gtk.Box padArea = Ui.Column(0);
    private readonly List<JsonElement> finishedDrawings = [];
    private bool hasSeenReading;

    public WordDrawingView(QuestionContext context) : base(context)
    {
        question = (WordDrawingQuestion)context.Question;
        wordRow.SetHalign(Gtk.Align.Center);
        readingArea.SetHalign(Gtk.Align.Center);
        readingArea.Append(Ui.TextButton("Show the reading", ShowReading));

        Widget.Append(Ui.Centered(Ui.Text(question.Meaning, "headline-text")));
        Widget.Append(PromptView.Create(question.Prompt, context));
        Widget.Append(wordRow);
        Widget.Append(readingArea);
        Widget.Append(padArea);
        ShowWord();
        _ = ShowNextPadAsync();
    }

    private int DrawnPartCount => question.Parts.Count(part => part.IsDrawn);

    private void ShowReading()
    {
        hasSeenReading = true;
        Ui.RemoveAllChildren(readingArea);
        readingArea.Append(Ui.Japanese(question.Reading, Theme, Ui.TitleSize, "muted"));
    }

    // The word as far as it is written

    /// <summary>The kana and the kanji written so far, with a blank for each kanji still to write.</summary>
    /// <param name="isWhole">Shows every kanji, once the answer has been judged.</param>
    /// <param name="colorClass">The style class that colours the word, if any.</param>
    private void ShowWord(bool isWhole = false, string? colorClass = null)
    {
        Ui.RemoveAllChildren(wordRow);
        var drawnPosition = 0;

        foreach (var part in question.Parts)
        {
            var isStillToWrite = part.IsDrawn && drawnPosition >= finishedDrawings.Count && !isWhole;
            wordRow.Append(isStillToWrite ? PromptView.BlankLetter(PromptView.DisplaySize) : Ui.Japanese(part.Text, Theme, PromptView.DisplaySize, colorClass));

            if (part.IsDrawn)
            {
                drawnPosition++;
            }
        }
    }

    // Drawing one kanji after another

    private async Task ShowNextPadAsync()
    {
        var drawing = await App.Engine.SendAsync<DrawingState>("drawing.start", new { position = finishedDrawings.Count });

        if (IsAnswered)
        {
            return;
        }

        var pad = new DrawingPad(App, drawing, isLocked: false, onFinished: FinishKanjiAsync);
        Ui.RemoveAllChildren(padArea);
        padArea.Append(pad.Widget);
    }

    private async Task FinishKanjiAsync(JsonElement judgedDrawing)
    {
        if (IsAnswered)
        {
            return;
        }

        finishedDrawings.Add(judgedDrawing);
        var isWordFinished = finishedDrawings.Count == DrawnPartCount;

        if (isWordFinished)
        {
            await SubmitAsync(Answers.WordDrawing(finishedDrawings, hasSeenReading));

            return;
        }

        ShowWord();
        await ShowNextPadAsync();
    }

    public override void ShowResult(Feedback feedback)
    {
        padArea.SetVisible(false);
        readingArea.SetVisible(hasSeenReading);
        ShowWord(isWhole: true, feedback.IsPassed ? "tone-good" : null);
    }
}
