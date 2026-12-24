using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Akarui.Windows.Views.Questions;

/// <summary>Find the kanji with each meaning in a short text.</summary>
public sealed class PassageView : QuestionView
{
    private readonly PassageQuestion question;
    private readonly Dictionary<string, string> foundSymbols = [];
    private readonly TextBlock goalText;

    public PassageView(QuestionContext context) : base(context)
    {
        question = (PassageQuestion)context.Question;
        goalText = Ui.Text("", Theme, Ui.TitleSize);
        goalText.HorizontalAlignment = HorizontalAlignment.Center;
        goalText.TextAlignment = TextAlignment.Center;
        AutomationProperties.SetLiveSetting(goalText, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);

        var lines = Ui.Column(18);

        foreach (var line in question.Lines)
        {
            lines.Children.Add(CreateTappableLine(line));
        }

        Content = Ui.Column(Theme.Gap * 1.5, goalText, lines);
        ShowCurrentGoal();
    }

    private PassageGoal? CurrentGoal
    {
        get
        {
            var foundCount = foundSymbols.Count;

            return foundCount < question.Goals.Count ? question.Goals[foundCount] : null;
        }
    }

    private void ShowCurrentGoal()
    {
        goalText.Text = CurrentGoal?.Meaning ?? "";
    }

    private WrapPanel CreateTappableLine(PassageLine line)
    {
        var letters = new WrapPanel { Spacing = 0 };

        foreach (var segment in line.Segments)
        {
            var isTappable = segment.Reading is not null;

            foreach (var letter in PromptView.SplitLetters(segment.Text))
            {
                letters.Children.Add(isTappable ? CreateLetterButton(letter) : Ui.Japanese(letter, Theme, Ui.HeadlineSize));
            }
        }

        return letters;
    }

    private Button CreateLetterButton(string letter)
    {
        var button = new Button
        {
            Content = Ui.Japanese(letter, Theme, Ui.HeadlineSize),
            Padding = new Thickness(2, 0, 2, 0),
            Margin = new Thickness(1, 0, 1, 0),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(0, 0, 0, 2),
            BorderBrush = new SolidColorBrush(Theme.Ghost),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };

        button.Click += async (_, _) => await ChooseAsync(letter);

        return button;
    }

    private async Task ChooseAsync(string letter)
    {
        var goal = CurrentGoal;

        if (IsAnswered || goal is null)
        {
            return;
        }

        foundSymbols[goal.Symbol] = letter;
        ShowCurrentGoal();

        var isLastGoal = foundSymbols.Count == question.Goals.Count;

        if (isLastGoal)
        {
            await SubmitAsync(Answers.Passage(foundSymbols));
        }
    }

    public override void ShowResult(Feedback feedback)
    {
        var column = Ui.Column(18);

        foreach (var line in question.Lines)
        {
            var sentence = Furigana.Create(line.Segments, Theme, Ui.HeadlineSize);
            var translation = Ui.Muted(line.Translation, Theme);
            column.Children.Add(Ui.Column(4, sentence, translation));
        }

        var goals = string.Join(" · ", question.Goals.Select(goal => $"{goal.Symbol} {goal.Meaning}"));
        column.Children.Add(Ui.Muted(goals, Theme));
        Content = column;
    }
}
