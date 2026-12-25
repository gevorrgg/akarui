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

/// <summary>Choose every option that fits, then check.</summary>
public sealed class SelectionView : QuestionView
{
    private readonly SelectionQuestion question;
    private readonly List<OptionButton> buttons = [];
    private readonly HashSet<string> selected = [];
    private readonly Button checkButton;

    public SelectionView(QuestionContext context) : base(context)
    {
        question = (SelectionQuestion)context.Question;

        var number = 1;

        foreach (var option in question.Options)
        {
            var button = new OptionButton(option, Theme, number);
            button.Click += (_, _) => Toggle(button.Value);
            buttons.Add(button);
            number++;
        }

        checkButton = Ui.PrimaryButton("Check", async (_, _) => await SubmitAsync(Answers.Selection(selected)));
        checkButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        checkButton.IsEnabled = false;

        Content = Ui.Column(
            Theme.Gap * 1.5,
            PromptView.Create(question.Prompt, context),
            OptionLayout.Arrange(buttons, question.Options, usesGrid: true),
            checkButton);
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

        checkButton.IsEnabled = selected.Count > 0;
    }

    public override void ShowResult(Feedback feedback)
    {
        checkButton.Visibility = Visibility.Collapsed;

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

    public override void HandleKey(KeyRoutedEventArgs args)
    {
        var index = ReadNumberKey(args);
        var isOption = index is int optionIndex && optionIndex < buttons.Count;

        if (isOption && !IsAnswered)
        {
            args.Handled = true;
            Toggle(buttons[index!.Value].Value);
        }
    }
}
