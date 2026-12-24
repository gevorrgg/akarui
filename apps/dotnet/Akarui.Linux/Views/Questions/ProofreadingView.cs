using System.Text.Json;
using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>One row of the card may be wrong. Which one, or is everything right?</summary>
public sealed class ProofreadingView : QuestionView
{
    private const string NothingIsWrong = "none";

    private readonly ProofreadingQuestion question;
    private readonly List<(string Value, Gtk.Button Button, Gtk.Box Content)> rowButtons = [];
    private string? givenAnswer;

    public ProofreadingView(QuestionContext context) : base(context)
    {
        question = (ProofreadingQuestion)context.Question;
        Widget.SetSpacing(10);
        Widget.Append(PromptView.BigCharacter(question.Symbol, Theme));
        var number = 1;

        foreach (var row in question.Rows)
        {
            var label = Ui.Muted(CardRowNames.Of(row.Row), "caption-text");
            var isMeaning = row.Row == "meaning";
            Gtk.Label text = isMeaning ? Ui.Text(row.Text, "body-large") : Ui.Japanese(row.Text, Theme, Ui.TitleSize);
            text.SetXalign(0);
            AddButton(Ui.Column(2, label, text), row.Row, number);
            number++;
        }

        AddButton(Ui.Column(0, Ui.Text("Everything is right", "body-large")), NothingIsWrong, number);
    }

    private void AddButton(Gtk.Box content, string value, int number)
    {
        var button = Gtk.Button.New();
        button.SetChild(content);
        button.AddCssClass("option");
        button.SetTooltipText($"Key {number}");
        button.OnClicked += async (_, _) => await ChooseAsync(value);
        rowButtons.Add((value, button, content));
        Widget.Append(button);
    }

    private async Task ChooseAsync(string value)
    {
        if (IsAnswered)
        {
            return;
        }

        givenAnswer = value;
        await SubmitAsync(Answers.Proofreading(value));
    }

    public override void ShowResult(Feedback feedback)
    {
        var solution = question.FalseRow ?? NothingIsWrong;

        foreach (var (value, button, content) in rowButtons)
        {
            var isSolution = value == solution;
            var isGivenAnswer = value == givenAnswer;
            button.SetCanTarget(false);

            if (isSolution)
            {
                button.AddCssClass("right");
            }
            else if (isGivenAnswer)
            {
                button.AddCssClass("wrong");
            }
            else
            {
                button.AddCssClass("dimmed");
            }

            var isWrongRow = value == question.FalseRow;

            if (isWrongRow)
            {
                content.Append(Ui.Muted($"Should be {question.CorrectText}", "caption-text"));
            }
        }
    }

    public override bool HandleKey(uint key)
    {
        var index = ReadNumberKey(key);
        var isOption = index is int optionIndex && optionIndex < rowButtons.Count;

        if (isOption && !IsAnswered)
        {
            _ = ChooseAsync(rowButtons[index!.Value].Value);

            return true;
        }

        return false;
    }
}
