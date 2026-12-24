using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>Find the kanji with each meaning in a short text.</summary>
public sealed class PassageView : QuestionView
{
    private readonly PassageQuestion question;
    private readonly Dictionary<string, string> foundSymbols = [];
    private readonly Gtk.Label goalText;

    public PassageView(QuestionContext context) : base(context)
    {
        question = (PassageQuestion)context.Question;
        goalText = Ui.Centered(Ui.Text("", "title-text"));

        var lines = Ui.Column(18);

        foreach (var line in question.Lines)
        {
            lines.Append(CreateTappableLine(line));
        }

        Widget.SetSpacing((int)(Theme.Gap * 1.5));
        Widget.Append(goalText);
        Widget.Append(lines);
        ShowCurrentGoal();
    }

    private PassageGoal? CurrentGoal
    {
        get
        {
            var foundCount = foundSymbols.Count;
            var hasGoalsLeft = foundCount < question.Goals.Count;

            return hasGoalsLeft ? question.Goals[foundCount] : null;
        }
    }

    private void ShowCurrentGoal()
    {
        goalText.SetText(CurrentGoal?.Meaning ?? "");
    }

    private Gtk.FlowBox CreateTappableLine(PassageLine line)
    {
        var letters = Ui.WrappingRow(0);

        foreach (var segment in line.Segments)
        {
            var isTappable = segment.Reading is not null;

            foreach (var letter in PromptView.SplitLetters(segment.Text))
            {
                Gtk.Widget letterWidget = isTappable ? CreateLetterButton(letter) : Ui.Japanese(letter, Theme, Ui.HeadlineSize);
                letters.Append(letterWidget);
            }
        }

        return letters;
    }

    private Gtk.Button CreateLetterButton(string letter)
    {
        var button = Gtk.Button.New();
        button.SetChild(Ui.Japanese(letter, Theme, Ui.HeadlineSize));
        button.AddCssClass("flat");
        button.OnClicked += async (_, _) => await ChooseAsync(letter);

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
        Ui.RemoveAllChildren(Widget);

        foreach (var line in question.Lines)
        {
            var sentence = Furigana.Create(line.Segments, Theme, Ui.HeadlineSize, wraps: true);
            var translation = Ui.Muted(line.Translation);
            Widget.Append(Ui.Column(4, sentence, translation));
        }

        var goals = string.Join(" · ", question.Goals.Select(goal => $"{goal.Symbol} {goal.Meaning}"));
        Widget.Append(Ui.Muted(goals));
    }
}
