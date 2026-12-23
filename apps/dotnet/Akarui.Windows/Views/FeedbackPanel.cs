using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views;

/// <summary>
/// The result of an answer: whether it was right and why, the character with its readings, how
/// well the learner knew it (with when it comes back for each choice), and why it was asked now.
/// </summary>
public sealed class FeedbackPanel : UserControl
{
    private readonly Feedback feedback;
    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly Func<string, Task> onContinue;
    private readonly List<ToggleButton> ratingButtons = [];
    private readonly TextBlock headline;
    private readonly Border frame;
    private readonly TextBlock reasonText;
    private string chosenRating;
    private bool isOverruled;

    public FeedbackPanel(Feedback feedback, AppState app, INavigator navigator, Func<string, Task> onContinue)
    {
        this.feedback = feedback;
        this.app = app;
        this.navigator = navigator;
        this.onContinue = onContinue;
        chosenRating = feedback.SuggestedRating;

        var theme = app.Theme;
        headline = Ui.Heading(feedback.Headline, theme, Ui.TitleSize);
        reasonText = Ui.Muted(feedback.Reason, theme, Ui.CaptionSize);
        reasonText.Visibility = Visibility.Collapsed;

        var column = Ui.Column(12, headline);
        AddExplanation(column, theme);
        column.Children.Add(CreateCharacterLine(theme));

        if (feedback.IsPassed && feedback.Ratings.Count > 0)
        {
            column.Children.Add(CreateRatings(theme));
        }

        column.Children.Add(CreateActions());
        column.Children.Add(reasonText);

        frame = Ui.Surface(column, theme.ToneSoftColor(feedback.Tone), Theme.CardRadius, 20);
        frame.MaxWidth = 680;
        AutomationProperties.SetLiveSetting(frame, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        AutomationProperties.SetName(frame, feedback.Headline);
        ShowTone(feedback.Tone);
        Content = frame;
    }

    public Button? ContinueButton { get; private set; }

    private void ShowTone(string tone)
    {
        var theme = app.Theme;
        headline.Foreground = new SolidColorBrush(theme.ToneColor(tone));
        frame.Background = new SolidColorBrush(theme.ToneSoftColor(tone));
    }

    private void AddExplanation(StackPanel column, Theme theme)
    {
        var explanations = new[] { feedback.Note, feedback.ConfusionText, feedback.TrapAdvice };

        foreach (var explanation in explanations)
        {
            if (!string.IsNullOrEmpty(explanation))
            {
                column.Children.Add(Ui.Text(explanation, theme));
            }
        }
    }

    /// <summary>The character, its meaning and readings with sound. Clicking it opens the card.</summary>
    private Grid CreateCharacterLine(Theme theme)
    {
        var line = feedback.CharacterLine;
        var row = new Grid { ColumnSpacing = 16 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var symbolButton = new Button
        {
            Content = Ui.Row(12, Ui.Japanese(line.Symbol, theme, 44), CenteredVertically(Ui.Text(line.Meaning, theme, Ui.BodyLargeSize))),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 0, 10, 0),
        };

        AutomationProperties.SetName(symbolButton, $"Open the card for {line.Symbol}");
        ToolTipService.SetToolTip(symbolButton, "Open the card");
        symbolButton.Click += async (_, _) => await navigator.OpenCharacterAsync(line.Symbol);

        var readings = new WrapPanel { Spacing = 14, VerticalAlignment = VerticalAlignment.Center };

        foreach (var reading in line.Readings)
        {
            var readingText = CharacterCardView.CreateReadingText(reading, theme, Ui.BodyLargeSize);
            readingText.VerticalAlignment = VerticalAlignment.Center;
            var speaker = CharacterCardView.SpeakerButton(reading.Spoken, $"Play {reading.Label}", app);
            readings.Children.Add(Ui.Row(2, readingText, speaker));
        }

        Grid.SetColumn(readings, 1);
        row.Children.Add(symbolButton);
        row.Children.Add(readings);

        return row;
    }

    private static T CenteredVertically<T>(T element) where T : FrameworkElement
    {
        element.VerticalAlignment = VerticalAlignment.Center;

        return element;
    }

    /// <summary>Again · Hard · Good · Easy, each with the time until it comes back.</summary>
    private Grid CreateRatings(Theme theme)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        AutomationProperties.SetName(grid, "How well did you know it?");

        for (var index = 0; index < feedback.Ratings.Count; index++)
        {
            var rating = feedback.Ratings[index];
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var label = new TextBlock { Text = rating.Label, FontSize = Ui.BodySize, HorizontalAlignment = HorizontalAlignment.Center };
            var interval = new TextBlock { Text = rating.IntervalText, FontSize = Ui.CaptionSize, Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center };
            var button = new ToggleButton
            {
                Content = Ui.Column(0, label, interval),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                CornerRadius = new CornerRadius(Theme.ControlRadius),
                Padding = new Thickness(8, 6, 8, 7),
                Tag = rating.Rating,
            };

            ToolTipService.SetToolTip(button, $"{rating.Label}: back in {rating.IntervalText} (key {index + 1})");
            button.Click += (_, _) => ChooseRating(rating.Rating);
            Grid.SetColumn(button, index);
            ratingButtons.Add(button);
            grid.Children.Add(button);
        }

        ShowChosenRating();

        return grid;
    }

    public void ChooseRating(string rating)
    {
        chosenRating = rating;
        ShowChosenRating();
    }

    /// <summary>Chooses a rating by its position, for the keys 1 to 4.</summary>
    public void ChooseRatingAt(int index)
    {
        var isAvailable = index >= 0 && index < feedback.Ratings.Count;

        if (isAvailable)
        {
            ChooseRating(feedback.Ratings[index].Rating);
        }
    }

    private void ShowChosenRating()
    {
        foreach (var button in ratingButtons)
        {
            button.IsChecked = (string)button.Tag == chosenRating;
        }
    }

    private StackPanel CreateActions()
    {
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };

        if (!string.IsNullOrEmpty(feedback.Reason))
        {
            var whyButton = Ui.TextButton("Why now?", (_, _) => ToggleReason());
            actions.Children.Add(whyButton);
        }

        if (feedback.CanBeOverruled)
        {
            var overruleButton = Ui.QuietButton("I was right", (sender, _) => Overrule((Button)sender));
            ToolTipService.SetToolTip(overruleButton, "Count it as correct, for example for a typo or an answer with the same meaning");
            actions.Children.Add(overruleButton);
        }

        ContinueButton = Ui.PrimaryButton("Continue", async (_, _) => await ContinueAsync());
        ToolTipService.SetToolTip(ContinueButton, "Continue (Enter)");
        actions.Children.Add(ContinueButton);

        return actions;
    }

    private void ToggleReason()
    {
        var isShown = reasonText.Visibility == Visibility.Visible;
        reasonText.Visibility = isShown ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>The learner knows the typed answer was right after all; it counts as Good.</summary>
    private void Overrule(Button overruleButton)
    {
        isOverruled = true;
        chosenRating = "good";
        headline.Text = "Counted as correct";
        overruleButton.Visibility = Visibility.Collapsed;
        ShowTone("good");
    }

    private bool isContinuing;

    public async Task ContinueAsync()
    {
        if (isContinuing)
        {
            return;
        }

        isContinuing = true;
        var rating = isOverruled ? "good" : chosenRating;
        await onContinue(rating);
    }
}
