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

/// <summary>Name words with the kanji. Only timed rounds start a countdown.</summary>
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
    private readonly DispatcherQueueTimer? timer;
    private int secondsLeft;

    public WordSprintView(QuestionContext context) : base(context)
    {
        question = (WordSprintQuestion)context.Question;
        secondsLeft = question.TimeLimitSeconds ?? 0;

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

        if (secondsLeft > 0)
        {
            timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(1);
            timer.Tick += async (_, _) => await CountDownAsync();
            timer.Start();
        }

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
        statusText.Text = question.ProgressText(foundWords.Count, secondsLeft);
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

    public override void Stop() => timer?.Stop();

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
