using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using VirtualKey = Windows.System.VirtualKey;

namespace Akarui.Windows.Views.Questions;

/// <summary>The engine's conversion of typed text: kana while typing, and one normal form for comparing.</summary>
public sealed record TypedText(string Kana, string Reading);

/// <summary>
/// A text box for answers. For kana answers, romaji turns into hiragana while typing (as with an
/// input method), except while a Japanese keyboard is composing, which already produces kana.
/// </summary>
public sealed class AnswerBox : TextBox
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
    private bool isComposing;
    private bool isConverting;
    private int conversionNumber;

    public AnswerBox(AppState app, string inputKind)
    {
        this.app = app;
        convertsToKana = inputKind == "kana";

        PlaceholderText = Placeholders.GetValueOrDefault(inputKind, "");
        FontSize = Ui.TitleSize;
        MinHeight = 52;
        Padding = new Thickness(14, 10, 14, 10);
        CornerRadius = new CornerRadius(Theme.ControlRadius);
        IsSpellCheckEnabled = false;
        IsTextPredictionEnabled = false;
        AutomationProperties.SetName(this, "Your answer");

        if (convertsToKana)
        {
            FontFamily = app.Theme.CharacterFont;
            Language = "ja";
        }

        if (inputKind == "number")
        {
            InputScope = new InputScope { Names = { new InputScopeName(InputScopeNameValue.Number) } };
        }

        TextCompositionStarted += (_, _) => isComposing = true;
        TextCompositionEnded += (_, _) => isComposing = false;
        TextChanged += async (_, _) => await ConvertWhileTypingAsync();
    }

    public bool IsEmpty => Text.Trim() == "";

    private async Task ConvertWhileTypingAsync()
    {
        var shouldConvert = convertsToKana && !isComposing && !isConverting;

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
            SelectionStart = Text.Length;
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
    private readonly Button checkButton;
    private readonly StackPanel column;

    public TypingView(QuestionContext context) : base(context)
    {
        question = (TypingQuestion)context.Question;
        answerBox = new AnswerBox(App, question.Input);
        answerBox.KeyDown += async (_, args) => await SubmitOnEnterAsync(args);
        answerBox.TextChanged += (_, _) => checkButton!.IsEnabled = !answerBox.IsEmpty;

        checkButton = Ui.PrimaryButton("Check", async (_, _) => await SubmitTextAsync());
        checkButton.IsEnabled = false;
        checkButton.VerticalAlignment = VerticalAlignment.Stretch;

        var inputRow = new Grid { ColumnSpacing = 10 };
        inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(checkButton, 1);
        inputRow.Children.Add(answerBox);
        inputRow.Children.Add(checkButton);

        column = Ui.Column(Theme.Gap * 1.5, PromptView.Create(question.Prompt, context), inputRow);
        Content = column;
        Loaded += (_, _) => answerBox.Focus(FocusState.Programmatic);
    }

    private async Task SubmitOnEnterAsync(KeyRoutedEventArgs args)
    {
        // Once answered, Enter belongs to the session: it continues.
        var isEnterForThisBox = args.Key == VirtualKey.Enter && !IsAnswered;

        if (isEnterForThisBox)
        {
            args.Handled = true;
            await SubmitTextAsync();
        }
    }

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
        answerBox.IsReadOnly = true;
        checkButton.Visibility = Visibility.Collapsed;

        if (!feedback.IsPassed)
        {
            column.Children.Add(CreateSolutionLine(question.Solution, question.Input == "kana", Theme));
        }
    }

    public static StackPanel CreateSolutionLine(string solution, bool isJapanese, Theme theme)
    {
        var label = Ui.Muted("Answer", theme, Ui.CaptionSize);
        label.VerticalAlignment = VerticalAlignment.Center;
        var solutionText = isJapanese ? Ui.Japanese(solution, theme, Ui.TitleSize) : Ui.Text(solution, theme, Ui.TitleSize);
        solutionText.FontWeight = FontWeights.SemiBold;
        var line = Ui.Row(12, label, solutionText);
        line.HorizontalAlignment = HorizontalAlignment.Center;

        return line;
    }
}

/// <summary>As many words with the kanji as the learner can name before the time is up.</summary>
public sealed class WordSprintView : QuestionView
{
    private readonly WordSprintQuestion question;
    private readonly AnswerBox answerBox;
    private readonly TextBlock statusText;
    private readonly TextBlock messageText;
    private readonly WrapPanel foundWordsPanel = new() { Spacing = 8, CentersLines = true };
    private readonly StackPanel column;
    private readonly StackPanel inputArea;
    private readonly Button doneButton;
    private readonly List<string> foundWords = [];
    private readonly Dictionary<string, string> readingsOfWords = [];
    private readonly DispatcherQueueTimer timer;
    private int secondsLeft;

    public WordSprintView(QuestionContext context) : base(context)
    {
        question = (WordSprintQuestion)context.Question;
        secondsLeft = question.TimeLimitSeconds;

        answerBox = new AnswerBox(App, "kana");
        answerBox.KeyDown += async (_, args) => await AddOnEnterAsync(args);

        var addButton = Ui.PrimaryButton("Add", async (_, _) => await AddWordAsync());
        var inputRow = new Grid { ColumnSpacing = 10 };
        inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(addButton, 1);
        inputRow.Children.Add(answerBox);
        inputRow.Children.Add(addButton);

        statusText = Ui.Muted("", Theme);
        statusText.HorizontalAlignment = HorizontalAlignment.Center;
        messageText = Ui.Muted("", Theme, Ui.CaptionSize);
        messageText.HorizontalAlignment = HorizontalAlignment.Center;
        AutomationProperties.SetLiveSetting(messageText, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);

        doneButton = Ui.QuietButton("That is all I know", async (_, _) => await SubmitAsync(Answers.WordSprint(foundWords)));
        doneButton.HorizontalAlignment = HorizontalAlignment.Center;
        doneButton.Visibility = Visibility.Collapsed;

        inputArea = Ui.Column(10, statusText, inputRow, messageText);
        column = Ui.Column(Theme.Gap * 1.5, PromptView.BigCharacter(question.Symbol, Theme), inputArea, foundWordsPanel, doneButton);
        Content = column;
        ShowStatus();

        timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(1);
        timer.Tick += async (_, _) => await CountDownAsync();
        timer.Start();

        Loaded += async (_, _) =>
        {
            answerBox.Focus(FocusState.Programmatic);
            await NormalizeWordReadingsAsync();
        };
    }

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
        statusText.Text = $"{secondsLeft} s · {foundWords.Count} of {question.GoalCount}";
    }

    private async Task CountDownAsync()
    {
        secondsLeft = Math.Max(0, secondsLeft - 1);
        ShowStatus();

        if (secondsLeft == 0)
        {
            await SubmitAsync(Answers.WordSprint(foundWords));
        }
    }

    private async Task AddOnEnterAsync(KeyRoutedEventArgs args)
    {
        var isEnterForThisBox = args.Key == VirtualKey.Enter && !IsAnswered;

        if (isEnterForThisBox)
        {
            args.Handled = true;
            await AddWordAsync();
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
            messageText.Text = "Not in the word list, or already found.";

            return;
        }

        foundWords.Add(matchingWord.Text);
        foundWordsPanel.Children.Add(CreateWordChip(matchingWord.Text));
        answerBox.Text = "";
        messageText.Text = "";
        doneButton.Visibility = Visibility.Visible;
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

    private Border CreateWordChip(string text)
    {
        return Ui.Surface(Ui.Japanese(text, Theme, Ui.TitleSize), Theme.AccentSoft, Theme.ControlRadius, 10);
    }

    public override void Stop() => timer.Stop();

    public override void ShowResult(Feedback feedback)
    {
        inputArea.Visibility = Visibility.Collapsed;
        doneButton.Visibility = Visibility.Collapsed;

        var missedWords = question.AcceptedWords.Where(word => !foundWords.Contains(word.Text)).Take(5);

        foreach (var word in missedWords)
        {
            var japanese = Ui.Japanese(word.Text, Theme, Ui.TitleSize);
            var reading = Ui.Japanese(word.Reading, Theme, Ui.BodySize, Theme.Muted);
            var meaning = Ui.Muted(word.Meaning, Theme);
            reading.VerticalAlignment = VerticalAlignment.Center;
            meaning.VerticalAlignment = VerticalAlignment.Center;
            column.Children.Add(Ui.Row(14, japanese, reading, meaning));
        }
    }
}
