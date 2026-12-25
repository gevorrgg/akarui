using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>A question answered by typing: a meaning in English, a reading in kana or romaji, or a number of strokes.</summary>
public sealed class TypingView : QuestionView
{
    private readonly TypingQuestion question;
    private readonly AnswerBox answerBox;
    private readonly Gtk.Button checkButton;

    public TypingView(QuestionContext context) : base(context)
    {
        question = (TypingQuestion)context.Question;
        answerBox = new AnswerBox(App, question.Input);
        // Once answered, Enter belongs to the session: it continues.
        answerBox.Entry.OnActivate += async (_, _) => await SubmitTextAsync();

        checkButton = Ui.PrimaryButton("Check", async () => await SubmitTextAsync());
        checkButton.SetSensitive(false);
        answerBox.Entry.OnChanged += (_, _) => checkButton.SetSensitive(!answerBox.IsEmpty);

        Widget.SetSpacing((int)(Theme.Gap * 1.5));
        Widget.Append(PromptView.Create(question.Prompt, context));
        Widget.Append(Ui.Row(10, answerBox.Entry, checkButton));
    }

    public override void FocusFirstControl() => answerBox.Entry.GrabFocus();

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
        checkButton.SetVisible(false);
    }
}
