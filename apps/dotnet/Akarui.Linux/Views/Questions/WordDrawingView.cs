using System.Text.Json;
using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>
/// Write one part at a time. Practice can reveal the reading and each finished part.
/// A word exam reveals neither until the whole answer has been submitted.
/// </summary>
public sealed class WordDrawingView : QuestionView
{
    private readonly WordDrawingQuestion question;
    private readonly Gtk.Box wordRow = Ui.Row(4);
    private readonly Gtk.Box readingArea = Ui.Column(0);
    private readonly Gtk.Box padArea = Ui.Column(0);
    private readonly WordDrawingSequence sequence;
    private bool hasSeenReading;

    public WordDrawingView(QuestionContext context) : base(context)
    {
        question = (WordDrawingQuestion)context.Question;
        sequence = new WordDrawingSequence(context.Step);
        wordRow.SetHalign(Gtk.Align.Center);
        readingArea.SetHalign(Gtk.Align.Center);
        if (sequence.OffersReading)
        {
            readingArea.Append(Ui.TextButton("Show the reading", ShowReading));
        }
        else
        {
            readingArea.SetVisible(false);
        }

        Widget.Append(Ui.Centered(Ui.Text(question.Meaning, "headline-text")));
        Widget.Append(PromptView.Create(question.Prompt, context));
        Widget.Append(wordRow);
        Widget.Append(readingArea);
        Widget.Append(padArea);
        ShowWord();
        _ = ShowNextPadAsync();
    }

    public override void Stop()
    {
        sequence.Stop();
        padArea.SetVisible(false);
    }

    private void ShowReading()
    {
        if (!sequence.OffersReading)
        {
            return;
        }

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
            var isStillToWrite = part.IsDrawn && !isWhole && !sequence.MayRevealPart(drawnPosition);
            Gtk.Widget letter = isStillToWrite
                ? PromptView.BlankLetter(PromptView.DisplaySize)
                : Ui.Japanese(part.Text, Theme, PromptView.DisplaySize, colorClass);
            if (isStillToWrite && drawnPosition < sequence.Position)
            {
                // Dim submitted slots without giving away their correct letters.
                letter.SetOpacity(0.35);
            }
            wordRow.Append(letter);

            if (part.IsDrawn)
            {
                drawnPosition++;
            }
        }
    }

    // Drawing one kanji after another

    private async Task ShowNextPadAsync()
    {
        var position = sequence.Position;
        var drawing = await sequence.StartPadAsync(App.Engine);
        if (drawing is null || !sequence.IsCurrent(position))
        {
            return;
        }

        var pad = new DrawingPad(App, drawing, isLocked: false, onFinished: result => FinishPartAsync(position, result),
            deferFeedback: Context.Step.IsExam);
        Ui.RemoveAllChildren(padArea);
        padArea.Append(pad.Widget);
    }

    private async Task FinishPartAsync(int position, JsonElement judgedDrawing)
    {
        if (!sequence.TryFinishPart(position, judgedDrawing))
        {
            return;
        }

        if (sequence.IsComplete)
        {
            await SubmitAsync(Answers.WordDrawing(sequence.Parts, hasSeenReading));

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
