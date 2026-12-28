using System.Text.Json;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views.Questions;

/// <summary>
/// Write one part at a time. Practice can reveal the reading and each finished part.
/// A word exam reveals neither until the whole answer has been submitted.
/// </summary>
public sealed class WordDrawingView : QuestionView
{
    private readonly WordDrawingQuestion question;
    private readonly StackPanel wordRow = Ui.Row(4);
    private readonly ContentControl readingArea = new() { HorizontalAlignment = HorizontalAlignment.Center };
    private readonly ContentControl padArea = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly WordDrawingSequence sequence;
    private bool hasSeenReading;

    public WordDrawingView(QuestionContext context) : base(context)
    {
        question = (WordDrawingQuestion)context.Question;
        sequence = new WordDrawingSequence(context.Step);
        wordRow.HorizontalAlignment = HorizontalAlignment.Center;
        if (sequence.OffersReading)
        {
            readingArea.Content = Ui.TextButton("Show the reading", (_, _) => ShowReading());
        }
        else
        {
            readingArea.Visibility = Visibility.Collapsed;
        }

        Content = Ui.Column(Theme.Gap, CreateMeaning(), PromptView.Create(question.Prompt, context), wordRow, readingArea, padArea);
        ShowWord();
        Loaded += async (_, _) => await ShowNextPadAsync();
    }

    public override void Stop()
    {
        sequence.Stop();
        padArea.Visibility = Visibility.Collapsed;
    }

    private TextBlock CreateMeaning()
    {
        var meaning = Ui.Centered(Ui.Text(question.Meaning, Theme, Ui.HeadlineSize));
        meaning.FontWeight = FontWeights.SemiBold;
        meaning.TextAlignment = TextAlignment.Center;

        return meaning;
    }

    private void ShowReading()
    {
        if (!sequence.OffersReading)
        {
            return;
        }

        hasSeenReading = true;
        readingArea.Content = Ui.Japanese(question.Reading, Theme, Ui.TitleSize, Theme.Muted);
    }

    // The word as far as it is written

    /// <summary>The kana and the kanji written so far, with a blank for each kanji still to write.</summary>
    /// <param name="isWhole">Shows every kanji, once the answer has been judged.</param>
    /// <param name="color">The colour of the word, when it is not the usual one.</param>
    private void ShowWord(bool isWhole = false, global::Windows.UI.Color? color = null)
    {
        wordRow.Children.Clear();
        var drawnPosition = 0;

        foreach (var part in question.Parts)
        {
            var isStillToWrite = part.IsDrawn && !isWhole && !sequence.MayRevealPart(drawnPosition);
            FrameworkElement letter = isStillToWrite
                ? PromptView.BlankLetter(Theme, Ui.DisplaySize)
                : Ui.Japanese(part.Text, Theme, Ui.DisplaySize, color);
            if (isStillToWrite && drawnPosition < sequence.Position)
            {
                // Dim submitted slots without giving away their correct letters.
                letter.Opacity = 0.35;
            }
            wordRow.Children.Add(letter);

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
        // In a low window the pad would start below the edge, and drawing on it does not scroll the page.
        pad.Loaded += (_, _) => pad.StartBringIntoView();
        padArea.Content = pad;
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
        padArea.Visibility = Visibility.Collapsed;
        readingArea.Visibility = hasSeenReading ? Visibility.Visible : Visibility.Collapsed;
        ShowWord(isWhole: true, feedback.IsPassed ? Theme.Good : null);
    }
}
