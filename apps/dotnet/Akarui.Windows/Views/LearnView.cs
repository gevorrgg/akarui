using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Akarui.Windows.Views;

/// <summary>
/// The home page. One thing matters here: the Start learning button. Around it, quietly, the next
/// character, what today holds and the recent days of study.
/// </summary>
public sealed partial class LearnView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private Button? startButton;

    public override async Task LoadAsync()
    {
        isEditingPins = false;
        var home = await App.GetHomeAsync();
        Content = PageStack.WithHeader(PageHeader.Create("Learn", Theme), CreatePage(CreateContent(home), 640));
    }

    private StackPanel CreateContent(HomeState home)
    {
        var column = Ui.Column(Theme.Gap);
        column.Children.Add(CreateLesson(home));
        column.Children.Add(CreateHero(home));
        column.Children.Add(CreateQuickPractice(home));
        column.Children.Add(CreateToday(home));

        return column;
    }

    private StackPanel CreateLesson(HomeState home)
    {
        var progress = new ProgressBar { Maximum = 1, Value = home.LessonProgress };
        var heading = Ui.Centered(Ui.Heading(home.LessonName, Theme));
        var preview = Ui.Centered(Ui.Japanese(home.LessonPreview, Theme));
        preview.TextAlignment = TextAlignment.Center;

        return Ui.Column(8, heading, preview, progress);
    }

    private StackPanel CreateHero(HomeState home)
    {
        var hero = Ui.Column(8);
        hero.Margin = new Thickness(0, 0, 0, 8);

        var nextCharacter = Ui.Japanese(home.NextSymbol, Theme, Theme.CharacterSize * 0.8);
        var nextCharacterButton = new Button
        {
            Content = nextCharacter,
            HorizontalAlignment = HorizontalAlignment.Center,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(24, 0, 24, 0),
        };

        AutomationProperties.SetName(nextCharacterButton, $"Next up: {home.NextSymbol}. Open its card");
        ToolTipService.SetToolTip(nextCharacterButton, "Next up. Open its card");
        nextCharacterButton.Click += async (_, _) => await Navigator.OpenCharacterAsync(home.NextSymbol);

        var work = Ui.Muted(home.SessionText, Theme, Ui.BodyLargeSize);
        work.HorizontalAlignment = HorizontalAlignment.Center;
        work.TextAlignment = TextAlignment.Center;

        hero.Children.Add(nextCharacterButton);
        hero.Children.Add(work);

        if (home.HasReachedLimit)
        {
            var limit = Ui.Muted(home.LimitText, Theme);
            limit.HorizontalAlignment = HorizontalAlignment.Center;
            limit.TextAlignment = TextAlignment.Center;
            hero.Children.Add(limit);
        }

        startButton = CreateStartButton(home);
        hero.Children.Add(startButton);

        if (home.KanaToConfirm is KanaToConfirm kana)
        {
            var knownButton = Ui.TextButton(kana.ButtonLabel, async (_, _) => await MarkKanaAsKnownAsync(kana));
            hero.Children.Add(Ui.Centered(knownButton));
        }

        return hero;
    }

    /// <summary>Marks the whole alphabet as known, once the learner has confirmed it.</summary>
    private async Task MarkKanaAsKnownAsync(KanaToConfirm kana)
    {
        var isConfirmed = await Navigator.ConfirmAsync(kana.Title, kana.Question, kana.ConfirmLabel, isDestructive: false);

        if (isConfirmed)
        {
            await App.Engine.SendAsync("kana.mark-known", new { script = kana.Script });
            await LoadAsync();
        }
    }

    /// <summary>Use the saved course profile; only Exercise Settings changes it.</summary>
    private Button CreateStartButton(HomeState home)
    {
        var button = Ui.PrimaryButton(home.StartLabel, (_, _) => Navigator.StartSession());
        button.FontSize = Ui.BodyLargeSize;
        button.FontWeight = FontWeights.SemiBold;
        button.HorizontalAlignment = HorizontalAlignment.Center;
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        button.Padding = new Thickness(26, 12, 26, 12);
        button.CornerRadius = new CornerRadius(Theme.CardRadius);
        button.MinHeight = 54;
        button.Loaded += (_, _) => button.Focus(FocusState.Programmatic);
        ToolTipService.SetToolTip(button, $"{home.StartLabel} (Enter)");

        return button;
    }

    private StackPanel CreateToday(HomeState home)
    {
        var goal = new ProgressBar { Maximum = 1, Value = home.GoalProgress };
        var today = Ui.Column(8, Ui.Muted(home.GoalText, Theme), goal,
            Ui.Muted(home.StreakText, Theme), ActivitySquaresView.Create(home.Activity, Theme));
        var todayLine = Ui.Muted(home.Today.Text, Theme, Ui.CaptionSize);
        todayLine.HorizontalAlignment = HorizontalAlignment.Center;
        today.Children.Add(todayLine);
        today.Margin = new Thickness(0, 8, 0, 0);

        return today;
    }

    public override void HandleKey(KeyRoutedEventArgs args)
    {
        if (isEditingPins)
        {
            if (args.Key == VirtualKey.Escape)
            {
                args.Handled = true;
                _ = LoadAsync();
            }

            return;
        }

        var isEnter = args.Key == VirtualKey.Enter;

        if (isEnter && !args.Handled && !IsEnterForFocusedControl(args, startButton))
        {
            args.Handled = true;
            Navigator.StartSession();
        }
    }
}
