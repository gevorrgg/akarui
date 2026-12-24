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
/// Studying: a new character to look at, a question, the result, and so on until the session is
/// done. The engine chooses every step; this view shows it and passes the learner's answers back.
/// Keyboard: Enter continues, Esc ends the session, 1–9 choose options, 1–4 choose a rating.
/// </summary>
public sealed class SessionView : AppView
{
    private const double ContentWidth = 680;

    private readonly IReadOnlyList<string>? onlySymbols;
    private readonly SessionFocus? focus;
    private readonly StudySession session;
    private readonly Grid layout = new();
    private readonly ProgressBar progressBar = new() { Minimum = 0, Maximum = 1, Height = 6, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock progressLabel = new() { FontSize = Ui.CaptionSize, VerticalAlignment = VerticalAlignment.Center, MinWidth = 52, TextAlignment = TextAlignment.Right };
    private readonly ScrollViewer stepArea = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
    private readonly Border feedbackArea = new() { Padding = new Thickness(16, 0, 16, 16) };
    private QuestionView? questionView;
    private FeedbackPanel? feedbackPanel;
    private Button? continueButton;
    private Button? giveUpButton;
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

        return bar;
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
        feedbackArea.Child = null;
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

    /// <summary>Lays out a step: a small label, the instruction, the body and the buttons under it.</summary>
    private void ShowStepContent(string? label, string? title, UIElement body, UIElement? answerBar)
    {
        var column = Ui.Column(Theme.Gap);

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

    private void ShowIntroduction(SessionStep step)
    {
        var card = CharacterCardView.Create(step.Card!, App);
        var knownButton = Ui.QuietButton("I know this already", async (_, _) => await RunAsync(MarkAsKnownAsync));
        ToolTipService.SetToolTip(knownButton, "Skip it: it will come back only as a review");
        continueButton = Ui.PrimaryButton("Got it", async (_, _) => await RunAsync(ContinueAfterIntroductionAsync));
        ToolTipService.SetToolTip(continueButton, "Got it (Enter)");

        var buttons = Ui.Row(10, knownButton, continueButton);
        buttons.HorizontalAlignment = HorizontalAlignment.Center;

        ShowStepContent(step.Label, step.Title, card, buttons);
        continueButton.Loaded += (_, _) => continueButton?.Focus(FocusState.Programmatic);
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

        giveUpButton = Ui.QuietButton("I don’t know", async (_, _) => await RunAsync(GiveUpAsync));
        giveUpButton.HorizontalAlignment = HorizontalAlignment.Center;

        ShowStepContent(step.Label, step.Title, view, giveUpButton);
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
        if (giveUpButton is not null)
        {
            giveUpButton.Visibility = Visibility.Collapsed;
        }

        questionView?.ShowResult(feedback);
        ShowProgress(feedback.Progress);
        SayIfAsked(feedback.SpeakNow);
        App.PlayEffect(feedback.SoundEffect);

        feedbackPanel = new FeedbackPanel(feedback, App, Navigator, async rating => await RunAsync(() => RateAsync(rating)));
        feedbackArea.Child = feedbackPanel;
        Appear(feedbackPanel);
        _ = FocusContinueSoonAsync();
    }

    /// <summary>Not at once: the Enter that sent the answer must not also skip the result.</summary>
    private async Task FocusContinueSoonAsync()
    {
        await Task.Delay(150);
        feedbackPanel?.ContinueButton?.Focus(FocusState.Programmatic);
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
        progressBar.Value = 1;
        var column = Ui.Column(Theme.Gap);

        if (!string.IsNullOrEmpty(summary.Text))
        {
            var text = Ui.Muted(summary.Text, Theme, Ui.BodyLargeSize);
            text.HorizontalAlignment = HorizontalAlignment.Center;
            text.TextAlignment = TextAlignment.Center;
            column.Children.Add(text);
        }

        AddSymbolGroup(column, "New", summary.NewSymbols);
        AddSymbolGroup(column, "To look at again", summary.MissedSymbols);

        if (summary.Categories.Count > 0)
        {
            column.Children.Add(CreateCategoryResults(summary.Categories));
        }

        var doneButton = Ui.QuietButton("Done", (_, _) => Navigator.ShowLearn());
        continueButton = Ui.PrimaryButton(summary.IsEmpty ? "Back" : "Study more", (_, _) => StudyMoreOrLeave(summary));
        var buttons = Ui.Row(10, doneButton, continueButton);
        buttons.HorizontalAlignment = HorizontalAlignment.Center;
        buttons.Margin = new Thickness(0, 12, 0, 0);

        ShowStepContent(null, summary.Title, column, buttons);
        continueButton.Loaded += (_, _) => continueButton?.Focus(FocusState.Programmatic);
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

    private void AddSymbolGroup(StackPanel column, string title, IReadOnlyList<string> symbols)
    {
        if (symbols.Count == 0)
        {
            return;
        }

        var heading = Ui.Muted(title, Theme, Ui.CaptionSize);
        heading.HorizontalAlignment = HorizontalAlignment.Center;
        var group = new WrapPanel { Spacing = 6, CentersLines = true };

        foreach (var symbol in symbols)
        {
            var button = new Button
            {
                Content = Ui.Japanese(symbol, Theme, 32),
                Background = new SolidColorBrush(Theme.Surface),
                CornerRadius = new CornerRadius(Theme.ControlRadius),
                Padding = new Thickness(10, 2, 10, 4),
            };

            AutomationProperties.SetName(button, $"Open the card for {symbol}");
            button.Click += async (_, _) => await Navigator.OpenCharacterAsync(symbol);
            group.Children.Add(button);
        }

        column.Children.Add(Ui.Column(6, heading, group));
    }

    private Grid CreateCategoryResults(IReadOnlyList<CategoryResult> categories)
    {
        var grid = new Grid { ColumnSpacing = 16, RowSpacing = 6, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        for (var index = 0; index < categories.Count; index++)
        {
            var category = categories[index];
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var name = Ui.Text(category.Name, Theme);
            var result = Ui.Muted($"{category.RightCount} of {category.AnswerCount}", Theme);
            Grid.SetRow(name, index);
            Grid.SetRow(result, index);
            Grid.SetColumn(result, 1);
            grid.Children.Add(name);
            grid.Children.Add(result);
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

        questionView?.HandleKey(args);
    }

    private void HandleFeedbackKey(KeyRoutedEventArgs args)
    {
        // The answer box is read-only by now, so Enter in it continues too.
        var isOtherButton = args.OriginalSource is Microsoft.UI.Xaml.Controls.Primitives.ButtonBase button && button != feedbackPanel!.ContinueButton;
        var isEnterForContinue = args.Key == VirtualKey.Enter && !isOtherButton;

        if (isEnterForContinue)
        {
            args.Handled = true;
            _ = feedbackPanel!.ContinueAsync();

            return;
        }

        var ratingIndex = args.Key - VirtualKey.Number1;
        var isRatingKey = ratingIndex >= 0 && ratingIndex < 4;

        if (isRatingKey)
        {
            args.Handled = true;
            feedbackPanel!.ChooseRatingAt(ratingIndex);
        }
    }

    private static void InvokeButton(Button button)
    {
        var peer = new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(button);
        var invoker = (Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)peer.GetPattern(Microsoft.UI.Xaml.Automation.Peers.PatternInterface.Invoke);
        invoker.Invoke();
    }
}
