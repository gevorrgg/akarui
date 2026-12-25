using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Views;

/// <summary>
/// What stands below an answered question. A right answer needs nothing but Continue: the question
/// itself shows it in green. After a miss: the correct answer with its sound, one line of explanation,
/// and for typed answers "I was right".
/// </summary>
public sealed class FeedbackPanel : UserControl
{
    private const double MaximumWidth = 680;

    private readonly AppState app;
    private readonly Func<bool, Task> onContinue;
    private bool isContinuing;

    /// <param name="onContinue">Goes on; true when the learner says the typed answer was right after all.</param>
    public FeedbackPanel(Feedback feedback, AppState app, Func<bool, Task> onContinue)
    {
        this.app = app;
        this.onContinue = onContinue;

        ContinueButton = Ui.PrimaryButton("Continue", async (_, _) => await ContinueAsync());
        ToolTipService.SetToolTip(ContinueButton, "Continue (Enter)");

        Content = feedback.IsPassed ? CreateRightAnswerPanel() : CreateMissPanel(feedback);
        MaxWidth = MaximumWidth;
        AutomationProperties.SetLiveSetting(this, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        AutomationProperties.SetName(this, feedback.IsPassed ? "Right" : $"The correct answer is {feedback.CorrectAnswer.Text}");
    }

    public Button ContinueButton { get; }

    private Button CreateRightAnswerPanel() => Ui.Centered(ContinueButton);

    private Border CreateMissPanel(Feedback feedback)
    {
        var column = Ui.Column(12, CreateCorrectAnswer(feedback.CorrectAnswer));

        if (feedback.Explanation != "")
        {
            column.Children.Add(Ui.Text(feedback.Explanation, app.Theme));
        }

        column.Children.Add(CreateButtons(feedback.CanBeOverruled));

        return Ui.Surface(column, app.Theme.Surface, Theme.CardRadius, 20);
    }

    /// <summary>The word or character, its reading and meaning, and a speaker.</summary>
    private Grid CreateCorrectAnswer(CorrectAnswer answer)
    {
        var theme = app.Theme;
        var row = new Grid { ColumnSpacing = 16 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var written = Ui.Japanese(answer.Text, theme, Ui.DisplaySize);
        written.TextWrapping = TextWrapping.NoWrap;

        var details = Ui.Column(0);
        details.VerticalAlignment = VerticalAlignment.Center;

        if (answer.Reading != "")
        {
            details.Children.Add(Ui.Japanese(answer.Reading, theme, Ui.BodyLargeSize));
        }

        var meaning = Ui.Text(answer.Meaning, theme, Ui.BodyLargeSize);
        meaning.FontWeight = FontWeights.SemiBold;
        details.Children.Add(meaning);

        var speaker = CharacterCardView.SpeakerButton(answer.Speech, $"Play {answer.Text}", app);
        speaker.VerticalAlignment = VerticalAlignment.Center;

        Grid.SetColumn(details, 1);
        Grid.SetColumn(speaker, 2);
        row.Children.Add(written);
        row.Children.Add(details);
        row.Children.Add(speaker);

        return row;
    }

    private StackPanel CreateButtons(bool canBeOverruled)
    {
        var buttons = Ui.Row(8);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;

        if (canBeOverruled)
        {
            var overruleButton = Ui.QuietButton("I was right", async (_, _) => await ContinueAsync(wasRight: true));
            ToolTipService.SetToolTip(overruleButton, "Count it as correct, for example for a typo or an answer with the same meaning");
            buttons.Children.Add(overruleButton);
        }

        buttons.Children.Add(ContinueButton);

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
