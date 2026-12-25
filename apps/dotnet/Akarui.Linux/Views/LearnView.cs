using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// The home page. One thing matters here: the Start learning button. Around it, quietly, the next
/// character, what today holds and the recent days of study.
/// </summary>
public sealed class LearnView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    public override string Title => "Learn";

    private Gtk.Button? startButton;

    public override async Task LoadAsync()
    {
        var home = await App.GetHomeAsync();
        var profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
        SetContent(Ui.Page(CreateContent(home, profiles), 640));
        startButton?.GrabFocus();
    }

    private Gtk.Box CreateContent(HomeState home, ProfilesState profiles)
    {
        var column = Ui.Column(Theme.Gap * 1.5);
        column.Append(CreateScriptChoice(home));
        column.Append(CreateHero(home, profiles));
        column.Append(CreateToday(home));

        return column;
    }

    /// <summary>Kanji, hiragana or katakana.</summary>
    private Gtk.Widget CreateScriptChoice(HomeState home)
    {
        var choice = new SegmentedChoice("What to learn", home.Scripts, home.Script);
        choice.Changed += async script => await ChangeScriptAsync(script);

        return choice.Widget;
    }

    private async Task ChangeScriptAsync(string script)
    {
        await App.ChangeSettingAsync("study", "script", script);
        await LoadAsync();
    }

    private Gtk.Box CreateHero(HomeState home, ProfilesState profiles)
    {
        var hero = Ui.Column(14);
        hero.SetMarginTop(24);
        hero.SetMarginBottom(8);

        var nextCharacterButton = Gtk.Button.New();
        nextCharacterButton.SetChild(Ui.Japanese(home.NextSymbol, Theme, Theme.CharacterSize * 1.1));
        nextCharacterButton.AddCssClass("flat");
        nextCharacterButton.SetHalign(Gtk.Align.Center);
        nextCharacterButton.SetTooltipText("Next up. Open its card");
        nextCharacterButton.OnClicked += async (_, _) => await Navigator.OpenCharacterAsync(home.NextSymbol);

        var work = Ui.Centered(Ui.Muted(home.WorkText, "body-large"));

        startButton = Ui.ToolButton(Ui.Icons.Play, "Start learning", () => Navigator.StartSession());
        startButton.AddCssClass("suggested-action");
        startButton.AddCssClass("start-button");
        startButton.SetHalign(Gtk.Align.Center);
        startButton.SetTooltipText("Start learning (Enter)");

        var profileButton = CreateProfileButton(home.Profile, profiles);

        hero.Append(nextCharacterButton);
        hero.Append(work);
        hero.Append(startButton);
        hero.Append(profileButton);

        if (home.HasReachedLimit)
        {
            hero.Append(Ui.Centered(Ui.Muted(home.LimitText)));
        }

        if (home.KanaToConfirm is KanaToConfirm kana)
        {
            var knownButton = Ui.QuietButton(kana.ButtonLabel, async () => await MarkKanaAsKnownAsync(kana));
            knownButton.SetHalign(Gtk.Align.Center);
            hero.Append(knownButton);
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
    private Gtk.MenuButton CreateProfileButton(ProfileSummary activeProfile, ProfilesState profiles)
    {
        var list = Ui.Column(2);
        var popover = Gtk.Popover.New();
        Gtk.CheckButton? firstChoice = null;

        foreach (var profile in profiles.Profiles)
        {
            var choice = Gtk.CheckButton.NewWithLabel(profile.Name);
            choice.SetGroup(firstChoice);
            firstChoice ??= choice;
            choice.SetActive(profile.Id == profiles.ActiveProfileId);
            choice.SetTooltipText(profile.Description);

            var profileId = profile.Id;
            choice.OnToggled += async (_, _) =>
            {
                if (choice.GetActive())
                {
                    popover.Popdown();
                    await ActivateProfileAsync(profileId);
                }
            };

            list.Append(choice);
        }

        list.SetMarginTop(6);
        list.SetMarginBottom(6);
        list.SetMarginStart(6);
        list.SetMarginEnd(6);
        popover.SetChild(list);

        var button = Gtk.MenuButton.New();
        button.SetLabel(activeProfile.Name);
        button.SetPopover(popover);
        button.AddCssClass("flat");
        button.AddCssClass("accent-text");
        button.SetHalign(Gtk.Align.Center);
        button.SetTooltipText(activeProfile.Description);

        return button;
    }

    private async Task ActivateProfileAsync(string profileId)
    {
        await App.Engine.SendAsync("profile.activate", new { id = profileId });
        await App.ReloadSettingsAsync();
        await LoadAsync();
    }

    private Gtk.Box CreateToday(HomeState home)
    {
        var today = Ui.Column(12, ActivitySquaresView.Create(home.Activity, Theme));
        today.Append(Ui.Centered(Ui.Muted(home.Today.Text, "caption-text")));
        today.SetMarginTop(24);

        return today;
    }

    public override bool HandleKey(uint key, Gdk.ModifierType modifiers)
    {
        var isEnter = key is Gdk.Constants.KEY_Return or Gdk.Constants.KEY_KP_Enter;

        if (isEnter && !IsEnterForFocusedControl(startButton))
        {
            Navigator.StartSession();

            return true;
        }

        return false;
    }
}
