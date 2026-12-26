using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>Name words with the kanji. Only timed rounds start a countdown.</summary>
public sealed class WordSprintView : QuestionView
{
    private readonly WordSprintQuestion question;
    private readonly AnswerBox answerBox;
    private readonly Gtk.Label statusText;
    private readonly Gtk.Label messageText;
    private readonly Gtk.FlowBox foundWordsPanel = Ui.WrappingRow(8, centersLines: true);
    private readonly Gtk.Box inputArea;
    private readonly Gtk.Button doneButton;
    private readonly List<string> foundWords = [];
    private readonly Dictionary<string, string> readingsOfWords = [];
    private int secondsLeft;
    private bool isCounting = true;

    public WordSprintView(QuestionContext context) : base(context)
    {
        question = (WordSprintQuestion)context.Question;
        secondsLeft = question.TimeLimitSeconds ?? 0;

        answerBox = new AnswerBox(App, "kana");
        answerBox.Entry.OnActivate += async (_, _) => await AddWordAsync();
        var addButton = Ui.PrimaryButton("Add", async () => await AddWordAsync());

        statusText = Ui.Centered(Ui.Muted(""));
        messageText = Ui.Centered(Ui.Muted("", "caption-text"));

        doneButton = Ui.QuietButton("That is all I know", async () => await SubmitAsync(Answers.WordSprint(foundWords)));
        doneButton.SetHalign(Gtk.Align.Center);
        doneButton.SetVisible(false);

        inputArea = Ui.Column(10, statusText, Ui.Row(10, answerBox.Entry, addButton), messageText);
        Widget.SetSpacing((int)(Theme.Gap * 1.5));
        Widget.Append(PromptView.BigCharacter(question.Symbol, Theme));
        Widget.Append(inputArea);
        Widget.Append(foundWordsPanel);
        Widget.Append(doneButton);
        ShowStatus();

        if (secondsLeft > 0)
        {
            _ = CountDownAsync();
        }

        _ = NormalizeWordReadingsAsync();
    }

    public override void FocusFirstControl() => answerBox.Entry.GrabFocus();

    private async Task NormalizeWordReadingsAsync()
    {
        foreach (var word in question.AcceptedWords)
        {
            var normalized = await App.Engine.SendAsync<TypedText>("text.to-kana", new { text = word.Reading, isFinished = true });
            readingsOfWords[word.Text] = normalized.Reading;
        }
    }

    private void ShowStatus()
    {
        statusText.SetText(question.ProgressText(foundWords.Count, secondsLeft));
    }

    private async Task CountDownAsync()
    {
        while (isCounting && secondsLeft > 0)
        {
            await Task.Delay(1000);

            if (!isCounting)
            {
                return;
            }

            secondsLeft = Math.Max(0, secondsLeft - 1);
            ShowStatus();
        }

        if (isCounting)
        {
            await SubmitAsync(Answers.WordSprint(foundWords));
        }
    }

    private async Task AddWordAsync()
    {
        if (IsAnswered || answerBox.IsEmpty)
        {
            return;
        }

        var typedText = answerBox.Text.Trim();
        var typed = await App.Engine.SendAsync<TypedText>("text.to-kana", new { text = typedText, isFinished = true });
        var matchingWord = FindUnfoundWord(typedText, typed.Reading);

        if (matchingWord is null)
        {
            messageText.SetText("Not in the word list, or already found.");

            return;
        }

        foundWords.Add(matchingWord.Text);
        foundWordsPanel.Append(CreateWordChip(matchingWord.Text));
        answerBox.Text = "";
        messageText.SetText("");
        doneButton.SetVisible(true);
        ShowStatus();
    }

    private SprintWord? FindUnfoundWord(string typedText, string typedReading)
    {
        foreach (var word in question.AcceptedWords)
        {
            var isAlreadyFound = foundWords.Contains(word.Text);
            var wordReading = readingsOfWords.GetValueOrDefault(word.Text, word.Reading);
            var isMatch = word.Text == typedText || wordReading == typedReading;

            if (isMatch && !isAlreadyFound)
            {
                return word;
            }
        }

        return null;
    }

    private Gtk.Widget CreateWordChip(string text)
    {
        var chip = Ui.Column(0, Ui.Japanese(text, Theme, Ui.TitleSize));
        chip.AddCssClass("segmented");

        return chip;
    }

    public override void Stop() => isCounting = false;

    public override void ShowResult(Feedback feedback)
    {
        inputArea.SetVisible(false);
        doneButton.SetVisible(false);

        var missedWords = question.AcceptedWords.Where(word => !foundWords.Contains(word.Text)).Take(5);

        foreach (var word in missedWords)
        {
            var japanese = Ui.Japanese(word.Text, Theme, Ui.TitleSize);
            var reading = Ui.Japanese(word.Reading, Theme, Ui.BodySize, "muted");
            var meaning = Ui.Muted(word.Meaning);
            reading.SetValign(Gtk.Align.Center);
            meaning.SetValign(Gtk.Align.Center);
            Widget.Append(Ui.Row(14, japanese, reading, meaning));
        }
    }
}
