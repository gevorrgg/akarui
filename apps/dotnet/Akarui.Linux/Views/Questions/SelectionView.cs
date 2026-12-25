using System.Diagnostics;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>Choose every option that fits, then check.</summary>
public sealed class SelectionView : QuestionView
{
    private readonly SelectionQuestion question;
    private readonly List<OptionButton> buttons = [];
    private readonly HashSet<string> selected = [];
    private readonly Gtk.Button checkButton;

    public SelectionView(QuestionContext context) : base(context)
    {
        question = (SelectionQuestion)context.Question;

        var number = 1;

        foreach (var option in question.Options)
        {
            var button = new OptionButton(option, Theme, number);
            button.Button.OnClicked += (_, _) => Toggle(button.Value);
            buttons.Add(button);
            number++;
        }

        checkButton = Ui.PrimaryButton("Check", async () => await SubmitAsync(Answers.Selection(selected)));
        checkButton.SetSensitive(false);

        Widget.SetSpacing((int)(Theme.Gap * 1.5));
        Widget.Append(PromptView.Create(question.Prompt, context));
        Widget.Append(OptionLayout.Arrange(buttons, question.Options, usesGrid: true));
        Widget.Append(checkButton);
    }

    private void Toggle(string value)
    {
        if (IsAnswered)
        {
            return;
        }

        var wasSelected = selected.Remove(value);

        if (!wasSelected)
        {
            selected.Add(value);
        }

        foreach (var button in buttons)
        {
            var isSelected = selected.Contains(button.Value);
            button.Show(isSelected ? OptionState.Chosen : OptionState.Open);
        }

        checkButton.SetSensitive(selected.Count > 0);
    }

    public override void ShowResult(Feedback feedback)
    {
        checkButton.SetVisible(false);

        foreach (var button in buttons)
        {
            var isSolution = question.Solutions.Contains(button.Value);
            var isSelected = selected.Contains(button.Value);
            var state = OptionState.Dimmed;

            if (isSolution)
            {
                state = OptionState.Right;
            }
            else if (isSelected)
            {
                state = OptionState.Wrong;
            }

            button.Show(state);

            if (!feedback.IsPassed)
            {
                button.ShowExplanation();
            }
        }
    }

    public override bool HandleKey(uint key)
    {
        var index = ReadNumberKey(key);
        var isOption = index is int optionIndex && optionIndex < buttons.Count;

        if (isOption && !IsAnswered)
        {
            Toggle(buttons[index!.Value].Value);

            return true;
        }

        return false;
    }
}
