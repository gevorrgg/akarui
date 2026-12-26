using System.Diagnostics;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>
/// A question with answers to choose from, by click or by number key; some have a time limit,
/// after which the question counts as not known.
/// </summary>
public sealed class ChoiceView : QuestionView
{
    private readonly ChoiceQuestion question;
    private readonly List<OptionButton> buttons = [];
    private readonly Gtk.Box promptArea;
    private readonly TimeBar? timeBar;
    private string? givenAnswer;

    public ChoiceView(QuestionContext context) : base(context)
    {
        question = (ChoiceQuestion)context.Question;
        promptArea = Ui.Column(0, PromptView.Create(question.Prompt, context));
        promptArea.SetHalign(Gtk.Align.Center);

        var number = 1;

        foreach (var option in question.Options)
        {
            var button = new OptionButton(option, Theme, number);
            button.Button.OnClicked += async (_, _) => await ChooseAsync(button.Value);
            buttons.Add(button);
            number++;
        }

        Widget.SetSpacing((int)(Theme.Gap * 1.5));
        Widget.Append(promptArea);

        if (question.TimeLimitSeconds is int seconds && seconds > 0)
        {
            timeBar = new TimeBar(seconds, async () => await SubmitAsync(Answers.Choice(null)));
            Widget.Append(timeBar.Bar);
        }

        Widget.Append(OptionLayout.Arrange(buttons, question.Options, question.Layout == "grid"));
    }

    private async Task ChooseAsync(string value)
    {
        if (IsAnswered)
        {
            return;
        }

        givenAnswer = value;
        await SubmitAsync(Answers.Choice(value));
    }

    public override void ShowResult(Feedback feedback)
    {
        foreach (var button in buttons)
        {
            var isSolution = button.Value == question.Solution;
            var isGivenAnswer = button.Value == givenAnswer;
            var state = OptionState.Dimmed;

            if (isSolution)
            {
                state = OptionState.Right;
            }
            else if (isGivenAnswer)
            {
                state = OptionState.Wrong;
            }

            button.Show(state);

            if (!feedback.IsPassed)
            {
                button.ShowExplanation();
            }
        }

        if (question.RevealedPrompt is Prompt revealedPrompt)
        {
            Ui.RemoveAllChildren(promptArea);
            promptArea.Append(PromptView.Create(revealedPrompt, Context));
        }
    }

    public override void Stop() => timeBar?.Stop();

    public override bool HandleKey(uint key)
    {
        var index = ReadNumberKey(key);
        var isOption = index is int optionIndex && optionIndex < buttons.Count;

        if (isOption && !IsAnswered)
        {
            _ = ChooseAsync(buttons[index!.Value].Value);

            return true;
        }

        return false;
    }
}
