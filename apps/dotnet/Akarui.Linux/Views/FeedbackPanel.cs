using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// The result of an answer: whether it was right and why, the character with its readings, how
/// well the learner knew it (with when it comes back for each choice), and why it was asked now.
/// </summary>
public sealed class FeedbackPanel
{
    private readonly Feedback feedback;
    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly Func<string, Task> onContinue;
    private readonly List<(string Rating, Gtk.ToggleButton Button)> ratingButtons = [];
    private readonly Gtk.Label headline;
    private readonly Gtk.Label reasonText;
    private string chosenRating;
    private string shownTone = "";
    private bool isOverruled;
    private bool isContinuing;

    public FeedbackPanel(Feedback feedback, AppState app, INavigator navigator, Func<string, Task> onContinue)
    {
        this.feedback = feedback;
        this.app = app;
        this.navigator = navigator;
        this.onContinue = onContinue;
        chosenRating = feedback.SuggestedRating;

        headline = Ui.Text(feedback.Headline, "title-text");
        reasonText = Ui.Muted(feedback.Reason, "caption-text");
        reasonText.SetVisible(false);

        Widget = Ui.Column(12, headline);
        Widget.AddCssClass("feedback");
        AddExplanation();
        Widget.Append(CreateCharacterLine());

        var hasRatings = feedback.IsPassed && feedback.Ratings.Count > 0;

        if (hasRatings)
        {
            Widget.Append(CreateRatings());
        }

        ContinueButton = Ui.PrimaryButton("Continue", async () => await ContinueAsync());
        ContinueButton.SetTooltipText("Continue (Enter)");
        Widget.Append(CreateActions());
        Widget.Append(reasonText);
        ShowTone(feedback.Tone);
    }

    public Gtk.Box Widget { get; }

    public Gtk.Button ContinueButton { get; }

    private void ShowTone(string tone)
    {
        if (shownTone != "")
        {
            Widget.RemoveCssClass(shownTone);
            headline.RemoveCssClass($"tone-{shownTone}");
        }

        var toneClass = tone is "good" or "fair" ? tone : "missed";
        Widget.AddCssClass(toneClass);
        headline.AddCssClass($"tone-{toneClass}");
        shownTone = toneClass;
    }

    private void AddExplanation()
    {
        string[] explanations = [feedback.Note, feedback.ConfusionText, feedback.TrapAdvice];

        foreach (var explanation in explanations)
        {
            if (!string.IsNullOrEmpty(explanation))
            {
                Widget.Append(Ui.Text(explanation));
            }
        }
    }

    /// <summary>The character, its meaning and readings with sound. Clicking it opens the card.</summary>
    private Gtk.Widget CreateCharacterLine()
    {
        var theme = app.Theme;
        var line = feedback.CharacterLine;

        var meaning = Ui.Text(line.Meaning, "body-large");
        meaning.SetValign(Gtk.Align.Center);

        var symbolButton = Gtk.Button.New();
        symbolButton.SetChild(Ui.Row(12, Ui.Japanese(line.Symbol, theme, 44), meaning));
        symbolButton.AddCssClass("flat");
        symbolButton.SetTooltipText($"Open the card for {line.Symbol}");
        symbolButton.OnClicked += async (_, _) => await navigator.OpenCharacterAsync(line.Symbol);

        var readings = Ui.WrappingRow(14);
        readings.SetValign(Gtk.Align.Center);
        readings.SetHexpand(true);

        foreach (var reading in line.Readings)
        {
            var readingText = CharacterCardView.CreateReadingText(reading, theme, Ui.BodyLargeSize);
            readingText.SetValign(Gtk.Align.Center);
            var speaker = CharacterCardView.SpeakerButton(reading.Spoken, $"Play {reading.Label}", app);
            readings.Append(Ui.Row(2, readingText, speaker));
        }

        return Ui.Row(16, symbolButton, readings);
    }

    /// <summary>Again · Hard · Good · Easy, each with the time until it comes back.</summary>
    private Gtk.Box CreateRatings()
    {
        var row = Ui.Row(8);
        row.SetHomogeneous(true);
        row.SetTooltipText("How well did you know it?");

        for (var index = 0; index < feedback.Ratings.Count; index++)
        {
            var rating = feedback.Ratings[index];
            var label = Gtk.Label.New(rating.Label);
            var interval = Gtk.Label.New(rating.IntervalText);
            interval.AddCssClass("caption-text");
            interval.SetOpacity(0.75);

            var button = Gtk.ToggleButton.New();
            button.SetChild(Ui.Column(0, label, interval));
            button.AddCssClass("rating");
            button.SetTooltipText($"{rating.Label}: back in {rating.IntervalText} (key {index + 1})");

            var ratingName = rating.Rating;
            button.OnClicked += (_, _) => ChooseRating(ratingName);
            ratingButtons.Add((ratingName, button));
            row.Append(button);
        }

        ShowChosenRating();

        return row;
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
        foreach (var (rating, button) in ratingButtons)
        {
            button.SetActive(rating == chosenRating);
        }
    }

    private Gtk.Box CreateActions()
    {
        var actions = Ui.Row(8);
        actions.SetHalign(Gtk.Align.End);

        if (!string.IsNullOrEmpty(feedback.Reason))
        {
            actions.Append(Ui.TextButton("Why now?", ToggleReason));
        }

        if (feedback.CanBeOverruled)
        {
            Gtk.Button? overruleButton = null;
            overruleButton = Ui.QuietButton("I was right", () => Overrule(overruleButton!));
            overruleButton.SetTooltipText("Count it as correct, for example for a typo or an answer with the same meaning");
            actions.Append(overruleButton);
        }

        actions.Append(ContinueButton);

        return actions;
    }

    private void ToggleReason()
    {
        reasonText.SetVisible(!reasonText.GetVisible());
    }

    /// <summary>The learner knows the typed answer was right after all; it counts as Good.</summary>
    private void Overrule(Gtk.Button overruleButton)
    {
        isOverruled = true;
        chosenRating = "good";
        headline.SetText("Counted as correct");
        overruleButton.SetVisible(false);
        ShowTone("good");
    }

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
