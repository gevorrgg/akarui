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
/// "Write it in Japanese": an English word and a sentence with a gap for it. The learner draws the
/// word one kanji at a time; its kana already stands in place. The reading is shown on request.
/// </summary>
public sealed class WordDrawingView : QuestionView
{
    private readonly WordDrawingQuestion question;
    private readonly StackPanel wordRow = Ui.Row(4);
    private readonly ContentControl readingArea = new() { HorizontalAlignment = HorizontalAlignment.Center };
    private readonly ContentControl padArea = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly List<JsonElement> finishedDrawings = [];
    private bool hasSeenReading;

    public WordDrawingView(QuestionContext context) : base(context)
    {
        question = (WordDrawingQuestion)context.Question;
        wordRow.HorizontalAlignment = HorizontalAlignment.Center;
        readingArea.Content = Ui.TextButton("Show the reading", (_, _) => ShowReading());

        Content = Ui.Column(Theme.Gap, CreateMeaning(), PromptView.Create(question.Prompt, context), wordRow, readingArea, padArea);
        ShowWord();
        Loaded += async (_, _) => await ShowNextPadAsync();
    }

    private int DrawnPartCount => question.Parts.Count(part => part.IsDrawn);

    private TextBlock CreateMeaning()
    {
        var meaning = Ui.Centered(Ui.Text(question.Meaning, Theme, Ui.HeadlineSize));
        meaning.FontWeight = FontWeights.SemiBold;
        meaning.TextAlignment = TextAlignment.Center;

        return meaning;
    }

    private void ShowReading()
    {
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
            var isStillToWrite = part.IsDrawn && drawnPosition >= finishedDrawings.Count && !isWhole;
            wordRow.Children.Add(isStillToWrite ? PromptView.BlankLetter(Theme, Ui.DisplaySize) : Ui.Japanese(part.Text, Theme, Ui.DisplaySize, color));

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
        // In a low window the pad would start below the edge, and drawing on it does not scroll the page.
        pad.Loaded += (_, _) => pad.StartBringIntoView();
        padArea.Content = pad;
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
        padArea.Visibility = Visibility.Collapsed;
        readingArea.Visibility = hasSeenReading ? Visibility.Visible : Visibility.Collapsed;
        ShowWord(isWhole: true, feedback.IsPassed ? Theme.Good : null);
    }
}
