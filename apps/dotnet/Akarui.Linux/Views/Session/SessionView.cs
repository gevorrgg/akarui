using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Linux.Views.Questions;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// Studying: a new character or word to look at, a question, the result, and so on until the session
/// is done. The engine chooses every step; this view shows it and passes the learner's answers back.
/// Keyboard: Enter continues, Esc ends the session, 1–9 choose options.
/// </summary>
/// <remarks>The summary at the end of a session is built in SessionView.Summary.</remarks>
public sealed partial class SessionView : AppView
{
    private const int ContentWidth = 680;

    private readonly IReadOnlyList<string>? onlySymbols;
    private readonly SessionFocus? focus;
    private readonly string sourcePage;
    private readonly StudySession session;
    private readonly Gtk.ProgressBar progressBar = Gtk.ProgressBar.New();
    private readonly Gtk.Label progressLabel = Gtk.Label.New("");
    private readonly Gtk.ScrolledWindow stepArea = Gtk.ScrolledWindow.New();
    private readonly Adw.Clamp stepClamp = Adw.Clamp.New();
    private readonly Adw.Clamp feedbackArea = Adw.Clamp.New();
    private readonly Gtk.Box markHost = Ui.Row(0);
    private Gtk.Box targetHost = Ui.Column(0);
    private MarkEditor? currentMark;
    private QuestionView? questionView;
    private FeedbackPanel? feedbackPanel;
    private Gtk.Button? continueButton;
    private bool isWorking;

    public SessionView(AppState app, INavigator navigator, IReadOnlyList<string>? onlySymbols, SessionFocus? focus = null, string sourcePage = "learn") : base(app, navigator)
    {
        this.onlySymbols = onlySymbols;
        this.focus = focus;
        this.sourcePage = sourcePage;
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
        // A native progress bar normally reserves 150 px, crowding out the bookmark at minimum width.
        progressBar.AddCssClass("lesson-progress");
        progressBar.SetHexpand(true);
        progressBar.SetValign(Gtk.Align.Center);
        progressBar.SetTooltipText("Session progress");
        progressLabel.AddCssClass("muted");
        progressLabel.AddCssClass("caption-text");
        progressLabel.SetSizeRequest(52, -1);
        progressLabel.SetXalign(1);

        var bar = Ui.Row(10, closeButton, progressBar, progressLabel, markHost);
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
        await ShowStepAsync(step);
    }

    public override void Leave()
    {
        App.Introduction.Cancel();
        questionView?.Stop();
        App.Speech.Stop();
    }

    // Steps

    /// <summary>Shows the step the engine chose: a new character or word, a question or the summary. With none of them, the session is over and Learn is shown.</summary>
    private async Task ShowStepAsync(SessionStep step)
    {
        questionView?.Stop();
        questionView = null;
        feedbackPanel = null;
        continueButton = null;
        feedbackArea.SetChild(null);
        ShowProgress(step.Progress);
        ShowMark(step.Mark, startsStep: true);

        if (step.IsIntroduction)
        {
            ShowIntroduction(step, CharacterCardView.Create(step.Card!, App));
        }
        else if (step.IsWordIntroduction)
        {
            ShowIntroduction(step, WordCardView.Create(step.Word!, App));
        }
        else if (step.IsQuestion)
        {
            ShowQuestion(step);
        }
        else if (step.IsSummary)
        {
            // Cards and Lessons can open directly from here, before Learn is next shown.
            if (App.Settings.Study.FollowsKanaCourse)
            {
                await App.ReloadSettingsAsync();
            }

            ShowSummary(step.Summary!);
        }
        else
        {
            Navigator.ShowPageNamed(sourcePage);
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

    /// <summary>Lays out a step: a small label (only over new cards), the instruction, the body and the buttons under it.</summary>
    private void ShowStepContent(string? label, string? title, Gtk.Widget body, Gtk.Widget? answerBar)
    {
        var column = Ui.Column(Theme.Gap);
        targetHost = Ui.Column(0);
        targetHost.SetVisible(false);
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
        column.Append(targetHost);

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

    /// <summary>A new character or word to look at before it is asked: "Got it" goes on, "I know this already" skips it to the reviews.</summary>
    private void ShowIntroduction(SessionStep step, Gtk.Box card)
    {
        continueButton = Ui.PrimaryButton("Got it", async () => await RunAsync(() => ContinueAsync()));
        continueButton.SetTooltipText("Got it (Enter)");

        var buttons = Ui.Row(10, KnownButton(step), continueButton);
        buttons.SetHalign(Gtk.Align.Center);

        if (step.SpeakNow is string text && step.SpeakAfterMs is int delay)
        {
            var play = App.Introduction.WhenShown(delay, () =>
            {
                var sound = App.Settings.Sound;
                _ = App.Speech.SpeakAsync(text, sound.Speed, 1, sound.VoiceName);
            });
            card.OnMap += (_, _) => play();
        }

        ShowStepContent(step.Label, step.Title, card, buttons);
        continueButton.GrabFocus();
    }

    private async Task ContinueAsync(bool wasRight = false)
    {
        await ShowStepAsync(await session.ContinueAsync(wasRight));
    }

    private Gtk.Button KnownButton(SessionStep step)
    {
        var button = Ui.QuietButton("I know this already", async () => await RunAsync(() => MarkAsKnownAsync(step)));
        button.SetTooltipText("Mark this as known and skip it for the rest of this session");
        return button;
    }

    private async Task MarkAsKnownAsync(SessionStep step)
    {
        if (session.Step != step || session.Feedback is not null)
        {
            return;
        }

        if (questionView is not null)
        {
            App.Speech.Stop();
        }
        await ShowStepAsync(await session.MarkAsKnownAsync());
    }

    /// <summary>Only the engine can offer a skip for an unambiguous practice target.</summary>
    private void ShowQuestion(SessionStep step)
    {
        var context = new QuestionContext(App, Navigator, step);
        var view = QuestionView.Create(context);
        // A timer or writing pad can finish just as its question is skipped.
        view.Answered += answer => questionView == view ? RunAsync(() => AnswerAsync(answer)) : Task.CompletedTask;
        questionView = view;

        var giveUp = Ui.QuietButton("I don’t know", async () => await RunAsync(GiveUpAsync));
        var buttons = step.CanMarkKnown ? Ui.Row(10, KnownButton(step), giveUp) : Ui.Row(0, giveUp);
        buttons.SetHalign(Gtk.Align.Center);

        ShowStepContent(null, step.Title, view.Widget, buttons);
        view.FocusFirstControl();
        SayIfAsked(step.SpeakNow);
    }

    private async Task AnswerAsync(object? answer)
    {
        var feedback = await session.AnswerAsync(answer);
        ShowFeedback(feedback);
    }

    /// <summary>Counts the question as not known and shows the right answer.</summary>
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

    /// <summary>Marks the answer right or wrong in the question, then shows Continue and, after a miss, the correct answer.</summary>
    private void ShowFeedback(Feedback feedback)
    {
        questionView?.ShowResult(feedback);
        ShowProgress(feedback.Progress);
        ShowMark(feedback.Mark);
        if (!feedback.HidesMarkedTargets)
        {
            ShowCheckedTargets(feedback.MarkedTargets);
        }
        SayIfAsked(feedback.SpeakNow);
        App.PlayEffect(feedback.SoundEffect);

        feedbackPanel = new FeedbackPanel(feedback, App, async wasRight => await RunAsync(() => ContinueAsync(wasRight)));
        feedbackArea.SetChild(Appear(feedbackPanel.Widget));
        _ = FocusContinueSoonAsync();
    }

    /// <summary>Not at once: the Enter that sent the answer must not also skip the result.</summary>
    private async Task FocusContinueSoonAsync()
    {
        await Task.Delay(150);
        feedbackPanel?.ContinueButton.GrabFocus();
    }

    /// <summary>Says the Japanese text the engine asked to be heard at this step, if any.</summary>
    private void SayIfAsked(string? speech)
    {
        if (speech is not null)
        {
            App.Say(speech);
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
                Navigator.ShowPageNamed(sourcePage);

                return;
            }

            await ShowStepAsync(summary);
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
        App.Introduction.Cancel();
        if (questionView is null)
        {
            App.Speech.Stop();
        }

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

    /// <summary>Esc ends the session; Enter continues; other keys go to the question until it is answered.</summary>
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

        // Space activates the focused button (including marks and skips), not the flashcard.
        if (key == Gdk.Constants.KEY_space && Navigator.Window.GetFocus() is Gtk.Button)
        {
            return false;
        }

        return questionView?.HandleKey(key) ?? false;
    }

    /// <summary>While the result is shown, Enter continues.</summary>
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

        return false;
    }
}
