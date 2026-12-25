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

/// <summary>A question answered by typing: a meaning in English, a reading in kana or romaji, or a number of strokes.</summary>
public sealed class TypingView : QuestionView
{
    private readonly TypingQuestion question;
    private readonly AnswerBox answerBox;
    private readonly Button checkButton;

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

        Content = Ui.Column(Theme.Gap * 1.5, PromptView.Create(question.Prompt, context), inputRow);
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
        answerBox.ShowResult(feedback.IsPassed);
        checkButton.Visibility = Visibility.Collapsed;
    }
}
