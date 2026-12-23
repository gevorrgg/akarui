using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>The engine's conversion of typed text: kana while typing, and one normal form for comparing.</summary>
public sealed record TypedText(string Kana, string Reading);

/// <summary>
/// A text box for answers. For kana answers, romaji turns into hiragana while typing (as with an
/// input method). Text from a Japanese input method is already kana and passes through unchanged.
/// </summary>
public sealed class AnswerBox
{
    private static readonly Dictionary<string, string> Placeholders = new()
    {
        ["kana"] = "Kana or romaji",
        ["romaji"] = "For example: ka",
        ["meaning"] = "In English",
        ["number"] = "Number of strokes",
    };

    private readonly AppState app;
    private readonly bool convertsToKana;
    private bool isConverting;
    private int conversionNumber;

    public AnswerBox(AppState app, string inputKind)
    {
        this.app = app;
        convertsToKana = inputKind == "kana";

        Entry = Gtk.Entry.New();
        Entry.SetPlaceholderText(Placeholders.GetValueOrDefault(inputKind, ""));
        Entry.SetHexpand(true);
        Entry.SetTooltipText("Your answer");
        Entry.AddCssClass("title-text");

        if (convertsToKana)
        {
            Entry.AddCssClass("japanese");
        }

        if (inputKind == "number")
        {
            Entry.SetInputPurpose(Gtk.InputPurpose.Digits);
        }

        Entry.OnChanged += async (_, _) => await ConvertWhileTypingAsync();
    }

    public Gtk.Entry Entry { get; }

    public string Text
    {
        get => Entry.GetText();
        set
        {
            Entry.SetText(value);
            Entry.SetPosition(-1);
        }
    }

    public bool IsEmpty => Text.Trim() == "";

    private async Task ConvertWhileTypingAsync()
    {
        var shouldConvert = convertsToKana && !isConverting;

        if (!shouldConvert)
        {
            return;
        }

        var typedText = Text;
        conversionNumber++;
        var thisConversion = conversionNumber;
        var converted = await app.Engine.SendAsync<TypedText>("text.to-kana", new { text = typedText, isFinished = false });
        var isStillCurrent = thisConversion == conversionNumber && Text == typedText;
        var hasChanged = converted.Kana != typedText;

        if (isStillCurrent && hasChanged)
        {
            isConverting = true;
            Text = converted.Kana;
            isConverting = false;
        }
    }

    /// <summary>The answer as typed, with a final "n" turned into ん for kana answers.</summary>
    public async Task<string> ReadFinishedTextAsync()
    {
        if (!convertsToKana)
        {
            return Text.Trim();
        }

        var converted = await app.Engine.SendAsync<TypedText>("text.to-kana", new { text = Text.Trim(), isFinished = true });

        return converted.Kana;
    }
}

public sealed class TypingView : QuestionView
{
    private readonly TypingQuestion question;
    private readonly AnswerBox answerBox;
    private readonly Gtk.Button checkButton;

    public TypingView(QuestionContext context) : base(context)
    {
        question = (TypingQuestion)context.Question;
        answerBox = new AnswerBox(App, question.Input);
        // Once answered, Enter belongs to the session: it continues.
        answerBox.Entry.OnActivate += async (_, _) => await SubmitTextAsync();

        checkButton = Ui.PrimaryButton("Check", async () => await SubmitTextAsync());
        checkButton.SetSensitive(false);
        answerBox.Entry.OnChanged += (_, _) => checkButton.SetSensitive(!answerBox.IsEmpty);

        Widget.SetSpacing((int)(Theme.Gap * 1.5));
        Widget.Append(PromptView.Create(question.Prompt, context));
        Widget.Append(Ui.Row(10, answerBox.Entry, checkButton));
    }

    public override void FocusFirstControl() => answerBox.Entry.GrabFocus();

    private async Task SubmitTextAsync()
    {
        if (IsAnswered || answerBox.IsEmpty)
        {
            return;
        }

        var answer = await answerBox.ReadFinishedTextAsync();
        answerBox.Text = answer;
        await SubmitAsync(Answers.Typing(answer));
    }

    public override void ShowResult(Feedback feedback)
    {
        answerBox.Entry.SetEditable(false);
        checkButton.SetVisible(false);

        if (!feedback.IsPassed)
        {
            Widget.Append(CreateSolutionLine(question.Solution, question.Input == "kana", Theme));
        }
    }

    public static Gtk.Box CreateSolutionLine(string solution, bool isJapanese, Theme theme)
    {
        var label = Ui.Muted("Answer", "caption-text");
        label.SetValign(Gtk.Align.Center);
        Gtk.Label solutionText = isJapanese ? Ui.Japanese(solution, theme, Ui.TitleSize) : Ui.Text(solution, "title-text");
        var line = Ui.Row(12, label, solutionText);
        line.SetHalign(Gtk.Align.Center);

        return line;
    }
}

/// <summary>As many words with the kanji as the learner can name before the time is up.</summary>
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
        secondsLeft = question.TimeLimitSeconds;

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

        _ = CountDownAsync();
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
        statusText.SetText($"{secondsLeft} s · {foundWords.Count} of {question.GoalCount}");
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
