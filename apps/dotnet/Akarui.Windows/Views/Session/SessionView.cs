using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Akarui.Windows.Views.Questions;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.System;

namespace Akarui.Windows.Views;

/// <summary>
/// Studying: a new character or word to look at, a question, the result, and so on until the session
/// is done. The engine chooses every step; this view shows it and passes the learner's answers back.
/// Keyboard: Enter continues, Esc ends the session, 1–9 choose options.
/// </summary>
/// <remarks>The summary at the end of a session is built in SessionView.Summary.</remarks>
public sealed partial class SessionView : AppView
{
    private const double ContentWidth = 680;

    private readonly IReadOnlyList<string>? onlySymbols;
    private readonly SessionFocus? focus;
    private readonly string sourcePage;
    private readonly StudySession session;
    private readonly Grid layout = new();
    private readonly ProgressBar progressBar = new() { Minimum = 0, Maximum = 1, Height = 6, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock progressLabel = new() { FontSize = Ui.CaptionSize, VerticalAlignment = VerticalAlignment.Center, MinWidth = 52, TextAlignment = TextAlignment.Right };
    private readonly ScrollViewer stepArea = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
    private readonly Border feedbackArea = new() { Padding = new Thickness(16, 0, 16, 16) };
    private readonly StackPanel markHost = Ui.Row(0);
    private StackPanel targetHost = Ui.Column(0);
    private MarkEditor? currentMark;
    private QuestionView? questionView;
    private FeedbackPanel? feedbackPanel;
    private Button? continueButton;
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
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var topBar = CreateTopBar();
        Grid.SetRow(stepArea, 1);
        Grid.SetRow(feedbackArea, 2);
        layout.Children.Add(topBar);
        layout.Children.Add(stepArea);
        layout.Children.Add(feedbackArea);
        Content = layout;
    }

    private Grid CreateTopBar()
    {
        var bar = new Grid { ColumnSpacing = 14, Padding = new Thickness(16, 8, 20, 8), MaxWidth = ContentWidth + 120 };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var closeButton = Ui.IconButton(Glyphs.Close, "End the session (Esc)", async (_, _) => await CloseAsync(), 36);
        closeButton.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        closeButton.BorderThickness = new Thickness(0);
        progressBar.Foreground = new SolidColorBrush(Theme.Accent);
        progressBar.Background = new SolidColorBrush(Theme.Ghost);
        progressBar.CornerRadius = new CornerRadius(3);
        AutomationProperties.SetName(progressBar, "Session progress");
        progressLabel.Foreground = new SolidColorBrush(Theme.Muted);

        Grid.SetColumn(progressBar, 1);
        Grid.SetColumn(progressLabel, 2);
        bar.Children.Add(closeButton);
        bar.Children.Add(progressBar);
        bar.Children.Add(progressLabel);
        Grid.SetColumn(markHost, 3);
        bar.Children.Add(markHost);

        return bar;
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
        feedbackArea.Child = null;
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

        stepArea.ChangeView(null, 0, null, disableAnimation: true);
    }

    private void ShowProgress(StepProgress? progress)
    {
        if (progress is null)
        {
            return;
        }

        progressBar.Value = progress.Share;
        progressLabel.Text = progress.Label;
    }

    private void ShowMessage(string text)
    {
        var message = Ui.Muted(text, Theme);
        message.HorizontalAlignment = HorizontalAlignment.Center;
        message.Margin = new Thickness(0, 80, 0, 0);
        stepArea.Content = message;
    }

    /// <summary>Lays out a step: a small label (only over new cards), the instruction, the body and the buttons under it.</summary>
    private void ShowStepContent(string? label, string? title, UIElement body, UIElement? answerBar)
    {
        var column = Ui.Column(Theme.Gap);
        targetHost = Ui.Column(0);
        targetHost.Visibility = Visibility.Collapsed;

        if (!string.IsNullOrEmpty(label))
        {
            var labelText = Ui.Muted(label, Theme, Ui.CaptionSize);
            labelText.HorizontalAlignment = HorizontalAlignment.Center;
            column.Children.Add(labelText);
        }

        if (!string.IsNullOrEmpty(title))
        {
            column.Children.Add(PromptView.Instruction(title, Theme));
        }

        column.Children.Add(body);
        column.Children.Add(targetHost);

        // The buttons stay in view at the bottom, however long the card is.
        feedbackArea.Child = answerBar is null ? null : CreateCenteredColumns(new Border { Child = answerBar, Padding = new Thickness(24, 8, 24, 4) }, ContentWidth);

        var page = new Border { Child = column, Padding = new Thickness(24, 12, 24, 32) };
        stepArea.Content = CreateCenteredColumns(page, ContentWidth);
        Appear(page);
    }

    /// <summary>A short, quiet fade between steps, or none when animations are off.</summary>
    private void Appear(UIElement element)
    {
        if (!Theme.UsesAnimations)
        {
            return;
        }

        element.Opacity = 0;
        var fade = new DoubleAnimation { From = 0, To = 1, Duration = TimeSpan.FromMilliseconds(160) };
        Storyboard.SetTarget(fade, element);
        Storyboard.SetTargetProperty(fade, "Opacity");
        var storyboard = new Storyboard();
        storyboard.Children.Add(fade);
        storyboard.Begin();
    }

    /// <summary>A new character or word to look at before it is asked: "Got it" goes on, "I know this already" skips it to the reviews.</summary>
    private void ShowIntroduction(SessionStep step, StackPanel card)
    {
        continueButton = Ui.PrimaryButton("Got it", async (_, _) => await RunAsync(() => ContinueAsync()));
        ToolTipService.SetToolTip(continueButton, "Got it (Enter)");

        var buttons = Ui.Row(10, KnownButton(step), continueButton);
        buttons.HorizontalAlignment = HorizontalAlignment.Center;

        if (step.SpeakNow is string text && step.SpeakAfterMs is int delay)
        {
            var play = App.Introduction.WhenShown(delay, () =>
            {
                var sound = App.Settings.Sound;
                _ = App.Speech.SpeakAsync(text, sound.Speed, 1, sound.VoiceName);
            });
            card.Loaded += (_, _) => play();
        }

        ShowStepContent(step.Label, step.Title, card, buttons);
        continueButton.Loaded += (_, _) => continueButton?.Focus(FocusState.Programmatic);
    }

    private async Task ContinueAsync(bool wasRight = false)
    {
        await ShowStepAsync(await session.ContinueAsync(wasRight));
    }

    private Button KnownButton(SessionStep step)
    {
        var button = Ui.QuietButton("I know this already", async (_, _) => await RunAsync(() => MarkAsKnownAsync(step)));
        ToolTipService.SetToolTip(button, "Mark this as known and skip it for the rest of this session");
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

        var giveUp = Ui.QuietButton("I don’t know", async (_, _) => await RunAsync(GiveUpAsync));
        var buttons = step.CanMarkKnown ? Ui.Row(10, KnownButton(step), giveUp) : Ui.Row(0, giveUp);
        buttons.HorizontalAlignment = HorizontalAlignment.Center;

        ShowStepContent(null, step.Title, view, buttons);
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
        feedbackArea.Child = feedbackPanel;
        Appear(feedbackPanel);
        _ = FocusContinueSoonAsync();
    }

    /// <summary>Not at once: the Enter that sent the answer must not also skip the result.</summary>
    private async Task FocusContinueSoonAsync()
    {
        await Task.Delay(150);
        feedbackPanel?.ContinueButton.Focus(FocusState.Programmatic);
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
    public override void HandleKey(KeyRoutedEventArgs args)
    {
        if (args.Key == VirtualKey.Escape)
        {
            args.Handled = true;
            _ = CloseAsync();

            return;
        }

        if (feedbackPanel is not null)
        {
            HandleFeedbackKey(args);

            return;
        }

        var isEnter = args.Key == VirtualKey.Enter;

        if (isEnter && continueButton is not null && !IsEnterForFocusedControl(args, continueButton))
        {
            args.Handled = true;
            InvokeButton(continueButton);

            return;
        }

        // Space activates the focused button (including marks and skips), not the flashcard.
        if (args.Key != VirtualKey.Space || args.OriginalSource is not Microsoft.UI.Xaml.Controls.Primitives.ButtonBase)
        {
            questionView?.HandleKey(args);
        }
    }

    /// <summary>While the result is shown, Enter continues.</summary>
    private void HandleFeedbackKey(KeyRoutedEventArgs args)
    {
        // The answer box is read-only by now, so Enter in it continues too.
        var isOtherButton = args.OriginalSource is Microsoft.UI.Xaml.Controls.Primitives.ButtonBase button && button != feedbackPanel!.ContinueButton;
        var isEnterForContinue = args.Key == VirtualKey.Enter && !isOtherButton;

        if (isEnterForContinue)
        {
            args.Handled = true;
            _ = feedbackPanel!.ContinueAsync();
        }
    }

    /// <summary>
    /// Presses a button from code, as a click would. WinUI buttons have no method for that, so the
    /// button's accessibility interface, which screen readers use to press it, does it.
    /// </summary>
    private static void InvokeButton(Button button)
    {
        var peer = new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(button);
        var invoker = (Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)peer.GetPattern(Microsoft.UI.Xaml.Automation.Peers.PatternInterface.Invoke);
        invoker.Invoke();
    }
}
