using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// The home page. One thing matters here: the Start learning button. Around it, quietly, the next
/// character, what today holds and the recent days of study.
/// </summary>
public sealed partial class LearnView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    public override string Title => "Learn";

    private Gtk.Button? startButton;

    public override async Task LoadAsync()
    {
        isEditingPins = false;
        var home = await App.GetHomeAsync();
        SetContent(Ui.Page(CreateContent(home), 640));
        startButton?.GrabFocus();
    }

    private Gtk.Box CreateContent(HomeState home)
    {
        var column = Ui.Column(Theme.Gap);
        column.Append(CreateLesson(home));
        column.Append(CreateHero(home));
        column.Append(CreateQuickPractice(home));
        column.Append(CreateToday(home));

        return column;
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
        nextCharacterButton.SetChild(Ui.Japanese(home.NextSymbol, Theme, Theme.CharacterSize * 0.8));
        nextCharacterButton.AddCssClass("flat");
        nextCharacterButton.SetHalign(Gtk.Align.Center);
        nextCharacterButton.SetTooltipText("Next up. Open its card");
        nextCharacterButton.OnClicked += async (_, _) => await Navigator.OpenCharacterAsync(home.NextSymbol);

        var work = Ui.Centered(Ui.Muted(home.SessionText, "body-large"));

        hero.Append(nextCharacterButton);
        hero.Append(work);

        if (home.HasReachedLimit)
        {
            hero.Append(Ui.Centered(Ui.Muted(home.LimitText)));
        }

        startButton = CreateStartButton(home);
        hero.Append(startButton);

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
        var button = Ui.PrimaryButton(home.StartLabel, () => Navigator.StartSession());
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
        var today = Ui.Column(8, Ui.Muted(home.GoalText), goal,
            Ui.Muted(home.StreakText), ActivitySquaresView.Create(home.Activity, Theme));
        today.Append(Ui.Centered(Ui.Muted(home.Today.Text, "caption-text")));
        today.SetMarginTop(8);

        return today;
    }

    public override bool HandleKey(uint key, Gdk.ModifierType modifiers)
    {
        if (isEditingPins)
        {
            if (key == Gdk.Constants.KEY_Escape)
            {
                _ = LoadAsync();

                return true;
            }

            return false;
        }

        var isEnter = key is Gdk.Constants.KEY_Return or Gdk.Constants.KEY_KP_Enter;

        if (isEnter && !IsEnterForFocusedControl(startButton))
        {
            Navigator.StartSession();

            return true;
        }

        return false;
    }
}
