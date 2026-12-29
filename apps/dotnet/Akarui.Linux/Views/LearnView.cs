using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// The home page. One thing matters here: the Start learning button. Around it, quietly, the next
/// character, what today holds and the daily goal.
/// </summary>
public sealed partial class LearnView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    public override string Title => "Learn";

    private Gtk.Button? startButton;
    private SessionFocus? startFocus;
    private readonly LearnDay day = new();
    private int homeRequest;

    public void CheckDay() => day.Check();

    public override void Leave()
    {
        homeRequest++;
        day.Stop();
    }

    public override async Task LoadAsync()
    {
        day.Stop();
        var request = ++homeRequest;
        var requestedOn = day.Today;
        var home = await App.GetHomeAsync();
        if (request != homeRequest) return;
        var route = Ui.Column(Theme.Gap, CreateLesson(home), CreateHero(home));
        var today = Ui.Column(0, CreateToday(home));
        var column = Ui.Column(Theme.Gap, route, CreateQuickPractice(home), today);
        SetContent(Ui.Page(column, 640));
        startButton?.GrabFocus();
        day.Observe(requestedOn, () => _ = RefreshDayAsync(route, today));
    }

    /// <summary>Keep the scroller and Quick Practice (including an open editor) mounted.</summary>
    private async Task RefreshDayAsync(Gtk.Box route, Gtk.Box today)
    {
        var request = ++homeRequest;
        try
        {
            var home = await App.GetHomeAsync();
            if (request != homeRequest) return;
            Ui.RemoveAllChildren(route);
            route.Append(CreateLesson(home));
            route.Append(CreateHero(home));
            Ui.RemoveAllChildren(today);
            today.Append(CreateToday(home));
        }
        catch (Exception error)
        {
            if (request == homeRequest) await Navigator.ShowErrorAsync("Could not refresh Learn", error);
        }
    }

    private Gtk.Box CreateLesson(HomeState home)
    {
        var progress = Gtk.ProgressBar.New();
        progress.SetFraction(home.LessonProgress);
        progress.AddCssClass("progress-track");
        var heading = Ui.Centered(Ui.Heading(home.LessonName));
        var preview = Ui.Centered(Ui.Japanese(home.LessonPreview, Theme, Ui.BodyLargeSize));

        return Ui.Column(8, heading, preview, progress);
    }

    private Gtk.Box CreateHero(HomeState home)
    {
        var hero = Ui.Column(8);
        hero.SetMarginTop(0);
        hero.SetMarginBottom(8);

        var nextCharacterButton = Gtk.Button.New();
        nextCharacterButton.SetChild(Ui.Japanese(home.NextSymbol, Theme, home.HeroSize(Theme.CharacterSize * 0.8)));
        nextCharacterButton.AddCssClass("flat");
        nextCharacterButton.SetHalign(Gtk.Align.Center);
        nextCharacterButton.SetTooltipText("Next up. Open its card");
        nextCharacterButton.OnClicked += async (_, _) => await new WordDetailDialog(App, Navigator).OpenAsync(home.NextWordId, home.NextSymbol);

        var work = Ui.Centered(Ui.Muted(home.SessionText, "body-large"));

        hero.Append(nextCharacterButton);
        hero.Append(work);

        if (home.HasReachedLimit)
        {
            hero.Append(Ui.Centered(Ui.Muted(home.LimitText)));
        }

        startFocus = home.PracticeOnly ? new SessionFocus(ExtraPractice: true) : null;
        startButton = home.CanStartSession ? CreateStartButton(home) : null;
        if (startButton is not null)
        {
            hero.Append(startButton);
        }

        if (home.KanaToConfirm is KanaToConfirm kana)
        {
            var knownButton = Ui.TextButton(kana.ButtonLabel, async () => await MarkKanaAsKnownAsync(kana));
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

    /// <summary>Use the saved course profile; only Exercise Settings changes it.</summary>
    private Gtk.Button CreateStartButton(HomeState home)
    {
        var button = Ui.PrimaryButton(home.StartLabel, () => Navigator.StartSession(focus: startFocus));
        button.SetHalign(Gtk.Align.Center);
        button.AddCssClass("start-button");
        button.SetTooltipText($"{home.StartLabel} (Enter)");

        return button;
    }

    private Gtk.Box CreateToday(HomeState home)
    {
        var goal = Gtk.ProgressBar.New();
        goal.SetFraction(home.GoalProgress);
        goal.AddCssClass("progress-track");
        var today = Ui.Column(8, Ui.Muted(home.GoalText), goal);
        var streak = Gtk.Button.New();
        streak.SetChild(Ui.Centered(Ui.Text(home.Today.Text + " · " + home.Activity.StreakText, "caption-text")));
        streak.AddCssClass("flat");
        streak.OnClicked += (_, _) =>
        {
            App.ShowStudyDays = true;
            Navigator.ShowPageNamed("profile");
        };
        streak.SetHalign(Gtk.Align.Center);
        streak.SetTooltipText("Show Study Days in Profile");
        today.Append(streak);
        today.SetMarginTop(8);

        return today;
    }

    public override bool HandleKey(uint key, Gdk.ModifierType modifiers)
    {
        // The native menu and dialog handle Escape in that order.
        if (isEditingPins) return false;

        var isEnter = key is Gdk.Constants.KEY_Return or Gdk.Constants.KEY_KP_Enter;

        if (isEnter && startButton is not null && !IsEnterForFocusedControl(startButton))
        {
            Navigator.StartSession(focus: startFocus);

            return true;
        }

        return false;
    }
}
