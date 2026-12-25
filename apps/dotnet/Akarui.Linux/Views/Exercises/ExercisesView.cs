using System.Globalization;
using System.Text.Json;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// Exercises as on the Mac: one column that lists what can be started (the session types, the JLPT
/// levels, liked exercises, then the library of exercises by kind); every row starts its session at
/// once. Difficult cards open a page of their own (see ExercisesView.DifficultCards.cs). The gear opens Exercise Settings as a page of its own (see ExercisesView.ExerciseSettings.cs),
/// and Back returns here.
/// </summary>
public sealed partial class ExercisesView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private const int PageWidth = 680;
    private const string HomePageTag = "home";

    private readonly Adw.NavigationView navigation = Adw.NavigationView.New();
    private readonly Gtk.Box homeColumn = Ui.Column(24);
    private ProfilesState profiles = null!;
    private List<ExerciseInfo> exercises = [];
    private RepeatsState repeats = null!;
    private IReadOnlyList<SettingsSection> learningSections = [];
    private IReadOnlyList<NamedChoice> categories = [];

    /// <summary>Set when likes, the session type in use or its kinds change, so the list is rebuilt on return.</summary>
    private bool homeIsStale;

    public override string Title => "Exercises";

    public override async Task LoadAsync()
    {
        await ReloadStateAsync();
        navigation.Add(CreateHomePage());
        navigation.OnPopped += (_, _) => RefreshHomeWhenBackOnIt();
        SetContentWithoutHeader(navigation);
    }

    private async Task ReloadStateAsync()
    {
        profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
        exercises = await App.Engine.SendAsync<List<ExerciseInfo>>("exercises");
        repeats = await App.Engine.SendAsync<RepeatsState>("repeats");
        var settings = await App.Engine.SendAsync<SettingsState>("settings");
        learningSections = settings.Sections.Where(section => section.IsForLearning).ToList();
        var activeSessionType = await App.Engine.SendAsync("profile.get", new { id = profiles.ActiveProfileId });
        categories = activeSessionType.GetProperty("categories").Deserialize<List<NamedChoice>>(AkaruiJson.Options) ?? [];
    }

    /// <summary>Back on the list: likes, the session type in use and its kinds may have changed meanwhile.</summary>
    private void RefreshHomeWhenBackOnIt()
    {
        if (navigation.GetVisiblePage()?.GetTag() == HomePageTag)
        {
            _ = RefreshHomeAsync();
        }
    }

    private async Task RefreshHomeAsync()
    {
        if (!homeIsStale)
        {
            return;
        }

        try
        {
            await ReloadStateAsync();
            homeIsStale = false;
            FillHome();
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("Exercises could not be shown again", error);
        }
    }

    private string ActiveSessionTypeName =>
        profiles.Profiles.FirstOrDefault(profile => profile.Id == profiles.ActiveProfileId)?.Name ?? "";

    /// <summary>The exercises of the script studied now.</summary>
    private IEnumerable<ExerciseInfo> ExercisesForTheScript => exercises.Where(exercise => exercise.SuitsScript);

    /// <summary>The exercises of one kind: liked first, then neither, then disliked; otherwise in the engine's order.</summary>
    private List<ExerciseInfo> ExercisesLikedFirst(string category) =>
        ExercisesForTheScript.Where(exercise => exercise.Category == category)
            .Select((exercise, index) => (exercise, index))
            .OrderBy(entry => entry.exercise.Preference switch { "like" => 0, "dislike" => 2, _ => 1 })
            .ThenBy(entry => entry.index)
            .Select(entry => entry.exercise)
            .ToList();

    // The list

    private Adw.NavigationPage CreateHomePage()
    {
        var header = Navigator.CreateHeaderBar("Exercises");
        var settingsButton = Ui.IconButton("emblem-system-symbolic", "Exercise Settings", () => navigation.Push(CreateSettingsPage()));
        header.PackEnd(settingsButton);

        FillHome();

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(Ui.Page(homeColumn, PageWidth));

        var page = Adw.NavigationPage.New(toolbar, "Exercises");
        page.SetTag(HomePageTag);

        return page;
    }

    private void FillHome()
    {
        Ui.RemoveAllChildren(homeColumn);
        homeColumn.Append(SessionTypesSection());
        homeColumn.Append(DifficultCardsSection());
        homeColumn.Append(JlptLevelsSection());

        if (FavoritesSection() is { } favorites)
        {
            homeColumn.Append(favorites);
        }

        homeColumn.Append(LibrarySection());
    }

    /// <summary>Every session type, the one Start Learning uses marked with a badge.</summary>
    private Gtk.Widget SessionTypesSection()
    {
        var group = ExerciseRows.Group("Sessions");

        foreach (var profile in profiles.Profiles)
        {
            var badge = profile.Id == profiles.ActiveProfileId ? "Start Learning" : null;
            var focus = new SessionFocus(ProfileId: profile.Id);
            group.Add(ExerciseRows.LaunchRow(ExerciseIcons.SessionType(profile.Id), profile.Name, profile.Description, badge, () => Navigator.StartSession(focus: focus)));
        }

        return ExerciseRows.Section(group, $"Start Learning uses {ActiveSessionTypeName}. Change it in Exercise Settings.");
    }

    /// <summary>A session of one JLPT level, from N5 to N1.</summary>
    private Gtk.Widget JlptLevelsSection()
    {
        var group = ExerciseRows.Group("JLPT");

        foreach (var level in ExerciseIcons.JlptLevelsEasiestFirst)
        {
            var focus = new SessionFocus(Level: level);
            group.Add(ExerciseRows.LaunchRow(ExerciseIcons.JlptLevel(level), $"JLPT N{level}", ExerciseIcons.JlptLevelDescription(level), null, () => Navigator.StartSession(focus: focus)));
        }

        return ExerciseRows.Section(group, $"Only the kanji of that level, new and known, in the mix of {ActiveSessionTypeName}.");
    }

    /// <summary>The liked exercises, or nothing when none is liked.</summary>
    private Gtk.Widget? FavoritesSection()
    {
        var favorites = ExercisesForTheScript.Where(exercise => exercise.Preference == "like").ToList();

        if (favorites.Count == 0)
        {
            return null;
        }

        var group = ExerciseRows.Group("Favorites");

        foreach (var exercise in favorites)
        {
            group.Add(ExerciseLaunchRow(exercise));
        }

        return ExerciseRows.Section(group, "Liked exercises come up more often in mixed sessions.");
    }

    /// <summary>One row per kind of exercise, each opening the page of that kind.</summary>
    private Gtk.Widget LibrarySection()
    {
        var library = ExerciseRows.Group("Library");

        foreach (var category in categories)
        {
            var exerciseCount = ExercisesLikedFirst(category.Value).Count;

            if (exerciseCount == 0)
            {
                continue;
            }

            library.Add(CategoryRow(category, exerciseCount));
        }

        return library;
    }

    private Adw.ActionRow CategoryRow(NamedChoice category, int exerciseCount)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(category.Label));
        row.SetSubtitle(Ui.Escape(category.Description));
        row.AddPrefix(ExerciseIcons.Category(category.Value));
        var count = Ui.Muted(exerciseCount.ToString(CultureInfo.CurrentCulture));
        count.AddCssClass("numeric");
        row.AddSuffix(count);
        row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));
        row.SetActivatable(true);
        row.OnActivated += (_, _) => navigation.Push(CreateCategoryPage(category));

        return row;
    }

    /// <summary>One kind of exercise: a row that starts a session of all of them, then the exercises of the learning plan and the extra ones.</summary>
    private Adw.NavigationPage CreateCategoryPage(NamedChoice category)
    {
        var practice = Adw.PreferencesGroup.New();
        var focus = new SessionFocus(Category: category.Value);
        practice.Add(ExerciseRows.LaunchRow(ExerciseIcons.Category(category.Value), $"Practice {category.Label}", category.Description, null, () => Navigator.StartSession(focus: focus)));

        var column = Ui.Column(24, practice);
        var exercisesOfKind = ExercisesLikedFirst(category.Value);

        AddExerciseGroup(column, "Main exercises", exercisesOfKind.Where(exercise => exercise.IsCore),
            "Your sessions are made of these. A heart brings one up more often, a thumbs-down less often.");
        AddExerciseGroup(column, "Extra exercises", exercisesOfKind.Where(exercise => !exercise.IsCore),
            "Click one to practise only it. A heart brings it into your sessions too.");

        return SubPage(category.Label, column);
    }

    private void AddExerciseGroup(Gtk.Box column, string title, IEnumerable<ExerciseInfo> exercisesOfGroup, string note)
    {
        var rows = exercisesOfGroup.Select(ExerciseLaunchRow).ToList();

        if (rows.Count == 0)
        {
            return;
        }

        var group = ExerciseRows.Group(title);
        rows.ForEach(group.Add);
        column.Append(ExerciseRows.Section(group, note));
    }

    /// <summary>A page pushed over the list, with its own title and a Back button.</summary>
    private static Adw.NavigationPage SubPage(string title, Gtk.Widget content)
    {
        var header = Adw.HeaderBar.New();
        header.SetTitleWidget(Adw.WindowTitle.New(title, ""));
        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(Ui.Page(content, PageWidth));

        return Adw.NavigationPage.New(toolbar, title);
    }

    /// <summary>One exercise: clicked, it starts a session of only it; beside it, the heart and the thumbs-down.</summary>
    private Adw.ActionRow ExerciseLaunchRow(ExerciseInfo exercise)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(exercise.Name));
        row.SetSubtitle(Ui.Escape(ExerciseRows.LaunchDetail(exercise)));

        if (exercise.CanBeHeard)
        {
            row.SetActivatable(true);
            row.SetTooltipText($"Start {exercise.Name}");
            var focus = new SessionFocus(ExerciseId: exercise.Id);
            row.OnActivated += (_, _) => Navigator.StartSession(focus: focus);
        }

        var like = new PreferenceButton("akarui-heart", "Like", "liked");
        var dislike = new PreferenceButton("akarui-dislike", "Dislike", "disliked");
        var preference = exercise.Preference;

        void ShowPreference()
        {
            like.Show(preference == "like", exercise.Name);
            dislike.Show(preference == "dislike", exercise.Name);
        }

        async Task ChoosePreferenceAsync(string chosen)
        {
            var previous = preference;
            preference = preference == chosen ? "neutral" : chosen;
            ShowPreference();

            try
            {
                exercises = await App.Engine.SendAsync<List<ExerciseInfo>>("exercise.prefer", new { id = exercise.Id, preference });
                homeIsStale = true;
            }
            catch (Exception error)
            {
                preference = previous;
                ShowPreference();
                await Navigator.ShowErrorAsync($"How you like “{exercise.Name}” could not be saved", error);
            }
        }

        like.Button.OnClicked += (_, _) => _ = ChoosePreferenceAsync("like");
        dislike.Button.OnClicked += (_, _) => _ = ChoosePreferenceAsync("dislike");
        ShowPreference();
        row.AddSuffix(Ui.Row(2, like.Button, dislike.Button));

        return row;
    }
}
