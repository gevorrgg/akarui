using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// What stands below an answered question. A right answer needs nothing but Continue: the question
/// itself shows it in green. After a miss: the correct answer with its sound, one line of explanation,
/// and for typed answers "I was right".
/// </summary>
public sealed class FeedbackPanel
{
    private const double AnswerSize = 40;

    private readonly AppState app;
    private readonly Func<bool, Task> onContinue;
    private bool isContinuing;

    /// <param name="onContinue">Goes on; true when the learner says the typed answer was right after all.</param>
    public FeedbackPanel(Feedback feedback, AppState app, Func<bool, Task> onContinue)
    {
        this.app = app;
        this.onContinue = onContinue;

        ContinueButton = Ui.PrimaryButton("Continue", async () => await ContinueAsync());
        ContinueButton.SetTooltipText("Continue (Enter)");

        Widget = feedback.IsPassed ? CreateRightAnswerPanel() : CreateMissPanel(feedback);
    }

    public Gtk.Widget Widget { get; }

    public Gtk.Button ContinueButton { get; }

    private Gtk.Button CreateRightAnswerPanel()
    {
        ContinueButton.SetHalign(Gtk.Align.Center);

        return ContinueButton;
    }

    private Gtk.Box CreateMissPanel(Feedback feedback)
    {
        var column = Ui.Column(12, CreateCorrectAnswer(feedback.CorrectAnswer));
        column.AddCssClass("feedback");

        if (feedback.Explanation != "")
        {
            column.Append(Ui.Text(feedback.Explanation));
        }

        column.Append(CreateButtons(feedback.CanBeOverruled));

        return column;
    }

    /// <summary>The word or character, its reading and meaning, and a speaker.</summary>
    private Gtk.Box CreateCorrectAnswer(CorrectAnswer answer)
    {
        var theme = app.Theme;
        var written = Ui.Japanese(answer.Text, theme, AnswerSize);
        written.SetWrap(false);

        var details = Ui.Column(0);
        details.SetValign(Gtk.Align.Center);
        details.SetHexpand(true);

        if (answer.Reading != "")
        {
            var reading = Ui.Japanese(answer.Reading, theme, Ui.BodyLargeSize);
            reading.SetXalign(0);
            details.Append(reading);
        }

        details.Append(Ui.Text(answer.Meaning, "body-large"));
        var speaker = CharacterCardView.SpeakerButton(answer.Speech, $"Play {answer.Text}", app);

        return Ui.Row(16, written, details, speaker);
    }

    private Gtk.Box CreateButtons(bool canBeOverruled)
    {
        var buttons = Ui.Row(8);
        buttons.SetHalign(Gtk.Align.End);

        if (canBeOverruled)
        {
            var overruleButton = Ui.QuietButton("I was right", async () => await ContinueAsync(wasRight: true));
            overruleButton.SetTooltipText("Count it as correct, for example for a typo or an answer with the same meaning");
            buttons.Append(overruleButton);
        }

        buttons.Append(ContinueButton);

        return buttons;
    }

    public async Task ContinueAsync(bool wasRight = false)
    {
        if (isContinuing)
        {
            return;
        }

        isContinuing = true;
        await onContinue(wasRight);
    }
}
