using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Linux.Views.Questions;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// Studying: a new character to look at, a question, the result, and so on until the session is
/// done. The engine chooses every step; this view shows it and passes the learner's answers back.
/// Keyboard: Enter continues, Esc ends the session, 1–9 choose options, 1–4 choose a rating.
/// </summary>
public sealed class SessionView : AppView
{
    private const int ContentWidth = 680;

    private readonly IReadOnlyList<string>? onlySymbols;
    private readonly SessionFocus? focus;
    private readonly StudySession session;
    private readonly Gtk.ProgressBar progressBar = Gtk.ProgressBar.New();
    private readonly Gtk.Label progressLabel = Gtk.Label.New("");
    private readonly Gtk.ScrolledWindow stepArea = Gtk.ScrolledWindow.New();
    private readonly Adw.Clamp stepClamp = Adw.Clamp.New();
    private readonly Adw.Clamp feedbackArea = Adw.Clamp.New();
    private QuestionView? questionView;
    private FeedbackPanel? feedbackPanel;
    private Gtk.Button? continueButton;
    private Gtk.Button? giveUpButton;
    private bool isWorking;

    public SessionView(AppState app, INavigator navigator, IReadOnlyList<string>? onlySymbols, SessionFocus? focus = null) : base(app, navigator)
    {
        this.onlySymbols = onlySymbols;
        this.focus = focus;
        session = new StudySession(app.Engine);
        BuildLayout();
    }

    private void BuildLayout()
    {
        stepClamp.SetMaximumSize(ContentWidth);
        stepClamp.SetTighteningThreshold(ContentWidth);
        stepArea.SetChild(stepClamp);
        stepArea.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.External);
        stepArea.SetVexpand(true);

        feedbackArea.SetMaximumSize(ContentWidth + 40);
        feedbackArea.SetMarginStart(16);
        feedbackArea.SetMarginEnd(16);
        feedbackArea.SetMarginBottom(16);

        var layout = Ui.Column(0, CreateTopBar(), stepArea, feedbackArea);
        SetContent(layout);
    }

    private Gtk.Widget CreateTopBar()
    {
        var closeButton = Ui.IconButton(Ui.Icons.Close, "End the session (Esc)", async () => await CloseAsync());
        progressBar.AddCssClass("progress-track");
        progressBar.SetHexpand(true);
        progressBar.SetValign(Gtk.Align.Center);
        progressBar.SetTooltipText("Session progress");
        progressLabel.AddCssClass("muted");
        progressLabel.AddCssClass("caption-text");
        progressLabel.SetSizeRequest(52, -1);
        progressLabel.SetXalign(1);

        var bar = Ui.Row(14, closeButton, progressBar, progressLabel);
        bar.SetMarginTop(8);
        bar.SetMarginBottom(8);
        bar.SetMarginStart(16);
        bar.SetMarginEnd(20);

        var clamp = Adw.Clamp.New();
        clamp.SetMaximumSize(ContentWidth + 120);
        clamp.SetChild(bar);

        return clamp;
    }

    public override async Task LoadAsync()
    {
        ShowMessage("Getting ready…");
        var step = await session.StartAsync(onlySymbols, focus);
        ShowStep(step);
    }

    public override void Leave()
    {
        questionView?.Stop();
        App.Speech.Stop();
    }

    // Steps

    private void ShowStep(SessionStep step)
    {
        questionView?.Stop();
        questionView = null;
        feedbackPanel = null;
        continueButton = null;
        giveUpButton = null;
        feedbackArea.SetChild(null);
        ShowProgress(step.Progress);

        if (step.IsIntroduction)
        {
            ShowIntroduction(step);
        }
        else if (step.IsQuestion)
        {
            ShowQuestion(step);
        }
        else if (step.IsSummary)
        {
            ShowSummary(step.Summary!);
        }
        else
        {
            Navigator.ShowLearn();
        }

        stepArea.GetVadjustment()?.SetValue(0);
    }

    private void ShowProgress(StepProgress? progress)
    {
        if (progress is null)
        {
            return;
        }

        progressBar.SetFraction(progress.Share);
        progressLabel.SetText(progress.Label);
    }

    private void ShowMessage(string text)
    {
        var message = Ui.Centered(Ui.Muted(text));
        message.SetMarginTop(80);
        stepClamp.SetChild(message);
    }

    /// <summary>Lays out a step: a small label, the instruction, the body and the buttons under it.</summary>
    private void ShowStepContent(string? label, string? title, Gtk.Widget body, Gtk.Widget? answerBar)
    {
        var column = Ui.Column(Theme.Gap);
        column.SetMarginTop(12);
        column.SetMarginBottom(32);
        column.SetMarginStart(24);
        column.SetMarginEnd(24);

        if (!string.IsNullOrEmpty(label))
        {
            column.Append(Ui.Centered(Ui.Muted(label, "caption-text")));
        }

        if (!string.IsNullOrEmpty(title))
        {
            column.Append(PromptView.Instruction(title));
        }

        column.Append(body);

        // The buttons stay in view at the bottom, however long the card is.
        if (answerBar is not null)
        {
            answerBar.SetMarginTop(8);
            answerBar.SetMarginBottom(4);
        }

        feedbackArea.SetChild(answerBar);
        stepClamp.SetChild(Appear(column));
    }

    /// <summary>A short, quiet fade between steps, or none when animations are off.</summary>
    private Gtk.Widget Appear(Gtk.Widget widget)
    {
        if (!Theme.UsesAnimations)
        {
            return widget;
        }

        var revealer = Gtk.Revealer.New();
        revealer.SetTransitionType(Gtk.RevealerTransitionType.Crossfade);
        revealer.SetTransitionDuration(160);
        revealer.SetChild(widget);
        revealer.SetRevealChild(false);
        GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () =>
        {
            revealer.SetRevealChild(true);

            return false;
        });

        return revealer;
    }

    private void ShowIntroduction(SessionStep step)
    {
        var card = CharacterCardView.Create(step.Card!, App);
        var knownButton = Ui.QuietButton("I know this already", async () => await RunAsync(MarkAsKnownAsync));
        knownButton.SetTooltipText("Skip it: it will come back only as a review");
        continueButton = Ui.PrimaryButton("Got it", async () => await RunAsync(ContinueAfterIntroductionAsync));
        continueButton.SetTooltipText("Got it (Enter)");

        var buttons = Ui.Row(10, knownButton, continueButton);
        buttons.SetHalign(Gtk.Align.Center);

        ShowStepContent(step.Label, step.Title, card, buttons);
        continueButton.GrabFocus();
        SayIfAsked(step.SpeakNow);
    }

    private async Task ContinueAfterIntroductionAsync()
    {
        ShowStep(await session.ContinueAsync());
    }

    private async Task MarkAsKnownAsync()
    {
        ShowStep(await session.MarkAsKnownAsync());
    }

    private void ShowQuestion(SessionStep step)
    {
        var context = new QuestionContext(App, Navigator, step);
        var view = QuestionView.Create(context);
        view.Answered += async answer => await RunAsync(() => AnswerAsync(answer));
        questionView = view;

        giveUpButton = Ui.QuietButton("I don’t know", async () => await RunAsync(GiveUpAsync));
        giveUpButton.SetHalign(Gtk.Align.Center);

        ShowStepContent(step.Label, step.Title, view.Widget, giveUpButton);
        view.FocusFirstControl();
        SayIfAsked(step.SpeakNow);
    }

    private async Task AnswerAsync(object? answer)
    {
        var feedback = await session.AnswerAsync(answer);
        ShowFeedback(feedback);
    }

    private async Task GiveUpAsync()
    {
        if (questionView is null || questionView.IsAnswered)
        {
            return;
        }

        questionView.GiveUp();
        var feedback = await session.GiveUpAsync();
        ShowFeedback(feedback);
    }

    private void ShowFeedback(Feedback feedback)
    {
        giveUpButton?.SetVisible(false);
        questionView?.ShowResult(feedback);
        ShowProgress(feedback.Progress);
        SayIfAsked(feedback.SpeakNow);
        App.PlayEffect(feedback.SoundEffect);

        feedbackPanel = new FeedbackPanel(feedback, App, Navigator, async rating => await RunAsync(() => RateAsync(rating)));
        feedbackArea.SetChild(Appear(feedbackPanel.Widget));
        _ = FocusContinueSoonAsync();
    }

    /// <summary>Not at once: the Enter that sent the answer must not also skip the result.</summary>
    private async Task FocusContinueSoonAsync()
    {
        await Task.Delay(150);
        feedbackPanel?.ContinueButton.GrabFocus();
    }

    private async Task RateAsync(string rating)
    {
        ShowStep(await session.RateAsync(rating));
    }

    private void SayIfAsked(string? speech)
    {
        if (speech is not null)
        {
            App.Say(speech);
        }
    }

    // The end

    private void ShowSummary(SessionSummary summary)
    {
        progressBar.SetFraction(1);
        var column = Ui.Column(Theme.Gap);

        if (!string.IsNullOrEmpty(summary.Text))
        {
            column.Append(Ui.Centered(Ui.Muted(summary.Text, "body-large")));
        }

        AddSymbolGroup(column, "New", summary.NewSymbols);
        AddSymbolGroup(column, "To look at again", summary.MissedSymbols);

        if (summary.Categories.Count > 0)
        {
            column.Append(CreateCategoryResults(summary.Categories));
        }

        var doneButton = Ui.QuietButton("Done", Navigator.ShowLearn);
        var continueLabel = summary.IsEmpty ? "Back" : "Study more";
        continueButton = Ui.PrimaryButton(continueLabel, () => StudyMoreOrLeave(summary));
        var buttons = Ui.Row(10, doneButton, continueButton);
        buttons.SetHalign(Gtk.Align.Center);

        ShowStepContent(null, summary.Title, column, buttons);
        continueButton.GrabFocus();
        _ = SyncAfterSessionAsync();
    }

    private void StudyMoreOrLeave(SessionSummary summary)
    {
        if (summary.IsEmpty)
        {
            Navigator.ShowLearn();

            return;
        }

        // Again, about the same: the same characters, session type, kind or exercise.
        Navigator.StartSession(onlySymbols, focus);
    }

    private void AddSymbolGroup(Gtk.Box column, string title, IReadOnlyList<string> symbols)
    {
        if (symbols.Count == 0)
        {
            return;
        }

        var heading = Ui.Centered(Ui.Muted(title, "caption-text"));
        var group = Ui.WrappingRow(6, centersLines: true);

        foreach (var symbol in symbols)
        {
            var button = Gtk.Button.New();
            button.SetChild(Ui.Japanese(symbol, Theme, 32));
            button.AddCssClass("tile");
            button.SetTooltipText($"Open the card for {symbol}");
            button.OnClicked += async (_, _) => await Navigator.OpenCharacterAsync(symbol);
            group.Append(button);
        }

        column.Append(Ui.Column(6, heading, group));
    }

    private static Gtk.Grid CreateCategoryResults(IReadOnlyList<CategoryResult> categories)
    {
        var grid = Gtk.Grid.New();
        grid.SetColumnSpacing(16);
        grid.SetRowSpacing(6);
        grid.SetHalign(Gtk.Align.Center);
        grid.SetMarginTop(8);

        for (var index = 0; index < categories.Count; index++)
        {
            var category = categories[index];
            grid.Attach(Ui.Text(category.Name), 0, index, 1, 1);
            grid.Attach(Ui.Muted($"{category.RightCount} of {category.AnswerCount}"), 1, index, 1, 1);
        }

        return grid;
    }

    private async Task SyncAfterSessionAsync()
    {
        try
        {
            await App.SyncIfConfiguredAsync();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or EngineException)
        {
            // The sync folder is not reachable now; the next sync tries again.
        }
    }

    /// <summary>Ends the session early. Answered questions count; a summary follows if there were any.</summary>
    private async Task CloseAsync()
    {
        await RunAsync(async () =>
        {
            questionView?.Stop();
            App.Speech.Stop();
            var summary = await session.CloseAsync();

            if (summary is null)
            {
                Navigator.ShowLearn();

                return;
            }

            ShowStep(summary);
        });
    }

    /// <summary>One request at a time; a double click must not answer twice.</summary>
    private async Task RunAsync(Func<Task> action)
    {
        if (isWorking)
        {
            return;
        }

        isWorking = true;

        try
        {
            await action();
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("The session could not go on", error);
        }
        finally
        {
            isWorking = false;
        }
    }

    // Keyboard

    public override bool HandleKey(uint key, Gdk.ModifierType modifiers)
    {
        if (key == Gdk.Constants.KEY_Escape)
        {
            _ = CloseAsync();

            return true;
        }

        if (feedbackPanel is not null)
        {
            return HandleFeedbackKey(key);
        }

        var isEnter = key is Gdk.Constants.KEY_Return or Gdk.Constants.KEY_KP_Enter;

        if (isEnter && continueButton is not null && !IsEnterForFocusedControl(continueButton))
        {
            continueButton.Activate();

            return true;
        }

        return questionView?.HandleKey(key) ?? false;
    }

    private bool HandleFeedbackKey(uint key)
    {
        var isEnter = key is Gdk.Constants.KEY_Return or Gdk.Constants.KEY_KP_Enter;
        // The answer box is read-only by now, so Enter in it continues too.
        var isOnOtherButton = IsEnterForFocusedControl(feedbackPanel!.ContinueButton) && !IsTypingInTextBox();

        if (isEnter && !isOnOtherButton)
        {
            _ = feedbackPanel.ContinueAsync();

            return true;
        }

        var ratingIndex = (int)key - (int)Gdk.Constants.KEY_1;
        var isRatingKey = ratingIndex >= 0 && ratingIndex < 4;

        if (isRatingKey)
        {
            feedbackPanel.ChooseRatingAt(ratingIndex);

            return true;
        }

        return false;
    }
}
