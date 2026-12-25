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
public sealed class LearnView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private Button? startButton;

    public override async Task LoadAsync()
    {
        var home = await App.GetHomeAsync();
        Content = CreatePage(CreateContent(home), 640);
    }

    private StackPanel CreateContent(HomeState home)
    {
        var column = Ui.Column(Theme.Gap * 1.5);
        column.Children.Add(CreateScriptChoice(home));
        column.Children.Add(CreateHero(home));
        column.Children.Add(CreateToday(home));

        return column;
    }

    /// <summary>Kanji, hiragana or katakana.</summary>
    private SegmentedChoice CreateScriptChoice(HomeState home)
    {
        var choice = new SegmentedChoice("What to learn", home.Scripts, home.Script, Theme)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
        };

        choice.Changed += async script => await ChangeScriptAsync(script);

        return choice;
    }

    private async Task ChangeScriptAsync(string script)
    {
        await App.ChangeSettingAsync("study", "script", script);
        await LoadAsync();
    }

    private StackPanel CreateHero(HomeState home)
    {
        var hero = Ui.Column(14);
        hero.Margin = new Thickness(0, 24, 0, 8);

        var nextCharacter = Ui.Japanese(home.NextSymbol, Theme, Theme.CharacterSize * 1.1);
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

        var work = Ui.Muted(home.WorkText, Theme, Ui.BodyLargeSize);
        work.HorizontalAlignment = HorizontalAlignment.Center;
        work.TextAlignment = TextAlignment.Center;

        startButton = Ui.PrimaryButton("Start learning", (_, _) => Navigator.StartSession());
        startButton.Content = Ui.Row(10, Ui.Icon(Glyphs.Play, 16), new TextBlock { Text = "Start learning", FontSize = Ui.BodyLargeSize, FontWeight = FontWeights.SemiBold });
        startButton.HorizontalAlignment = HorizontalAlignment.Center;
        startButton.Padding = new Thickness(40, 16, 40, 17);
        startButton.CornerRadius = new CornerRadius(Theme.CardRadius);
        startButton.MinWidth = 260;
        ToolTipService.SetToolTip(startButton, "Start learning (Enter)");
        AutomationProperties.SetName(startButton, "Start learning");
        startButton.Loaded += (_, _) => startButton.Focus(FocusState.Programmatic);

        var profileButton = Ui.TextButton(home.Profile.Name, async (sender, _) => await ShowProfilesAsync((FrameworkElement)sender));
        profileButton.HorizontalAlignment = HorizontalAlignment.Center;
        ToolTipService.SetToolTip(profileButton, home.Profile.Description);

        hero.Children.Add(nextCharacterButton);
        hero.Children.Add(work);
        hero.Children.Add(startButton);
        hero.Children.Add(profileButton);

        if (home.HasReachedLimit)
        {
            var limit = Ui.Muted(home.LimitText, Theme);
            limit.HorizontalAlignment = HorizontalAlignment.Center;
            limit.TextAlignment = TextAlignment.Center;
            hero.Children.Add(limit);
        }

        if (home.KanaToConfirm is KanaToConfirm kana)
        {
            var knownButton = Ui.QuietButton(kana.ButtonLabel, async (_, _) => await MarkKanaAsKnownAsync(kana));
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

    /// <summary>The kinds of study, such as "Daily mix" or "Only reviews", to switch between.</summary>
    private async Task ShowProfilesAsync(FrameworkElement anchor)
    {
        var profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
        var menu = new MenuFlyout();

        foreach (var profile in profiles.Profiles)
        {
            var isActive = profile.Id == profiles.ActiveProfileId;
            var item = new ToggleMenuFlyoutItem { Text = profile.Name, IsChecked = isActive };
            ToolTipService.SetToolTip(item, profile.Description);
            item.Click += async (_, _) => await ActivateProfileAsync(profile.Id);
            menu.Items.Add(item);
        }

        menu.ShowAt(anchor);
    }

    private async Task ActivateProfileAsync(string profileId)
    {
        await App.Engine.SendAsync("profile.activate", new { id = profileId });
        await App.ReloadSettingsAsync();
        await LoadAsync();
    }

    private StackPanel CreateToday(HomeState home)
    {
        var today = Ui.Column(12, ActivitySquaresView.Create(home.Activity, Theme));
        var todayLine = Ui.Muted(home.Today.Text, Theme, Ui.CaptionSize);
        todayLine.HorizontalAlignment = HorizontalAlignment.Center;
        today.Children.Add(todayLine);
        today.Margin = new Thickness(0, 24, 0, 0);

        return today;
    }

    public override void HandleKey(KeyRoutedEventArgs args)
    {
        var isEnter = args.Key == VirtualKey.Enter;

        if (isEnter && !IsEnterForFocusedControl(args, startButton))
        {
            args.Handled = true;
            Navigator.StartSession();
        }
    }
}
