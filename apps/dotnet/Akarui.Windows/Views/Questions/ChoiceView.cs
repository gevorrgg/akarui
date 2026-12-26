using System.Diagnostics;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Akarui.Windows.Views.Questions;

/// <summary>
/// A question with answers to choose from, by click or by number key; some have a time limit,
/// after which the question counts as not known.
/// </summary>
public sealed class ChoiceView : QuestionView
{
    private readonly ChoiceQuestion question;
    private readonly List<OptionButton> buttons = [];
    private readonly StackPanel promptArea;
    private readonly TimeBar? timeBar;
    private string? givenAnswer;

    public ChoiceView(QuestionContext context) : base(context)
    {
        question = (ChoiceQuestion)context.Question;
        promptArea = PromptView.Create(question.Prompt, context);

        var number = 1;

        foreach (var option in question.Options)
        {
            var button = new OptionButton(option, Theme, number);
            button.Click += async (_, _) => await ChooseAsync(button.Value);
            buttons.Add(button);
            number++;
        }

        var column = Ui.Column(Theme.Gap * 1.5, promptArea);

        if (question.TimeLimitSeconds is int seconds && seconds > 0)
        {
            timeBar = new TimeBar(seconds, Theme, async () => await SubmitAsync(Answers.Choice(null)));
            column.Children.Add(timeBar);
        }

        column.Children.Add(OptionLayout.Arrange(buttons, question.Options, question.Layout == "grid"));
        Content = column;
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
            var revealed = PromptView.Create(revealedPrompt, Context);
            promptArea.Children.Clear();
            promptArea.Children.Add(revealed);
        }
    }

    public override void Stop() => timeBar?.Stop();

    public override void HandleKey(KeyRoutedEventArgs args)
    {
        var index = ReadNumberKey(args);
        var isOption = index is int optionIndex && optionIndex < buttons.Count;

        if (isOption && !IsAnswered)
        {
            args.Handled = true;
            _ = ChooseAsync(buttons[index!.Value].Value);
        }
    }
}
