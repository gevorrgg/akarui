using System.Globalization;
using System.Text.Json;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Akarui.Windows.Views;

/// <summary>
/// Exercises as on the Mac: one column that lists what can be started (the session types, the JLPT
/// levels, liked exercises, then the library of exercises by kind); every row starts its session at
/// once. Difficult cards open a page of their own (see ExercisesView.DifficultCards.cs). The gear opens Exercise Settings as a page of its own (see ExercisesView.ExerciseSettings.cs),
/// and Back returns here.
/// </summary>
public sealed partial class ExercisesView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private const double PageWidth = 680;

    private readonly StackPanel homeColumn = Ui.Column(24);
    private PageStack stack = null!;
    private ProfilesState profiles = null!;
    private List<ExerciseInfo> exercises = [];
    private RepeatsState repeats = null!;
    private IReadOnlyList<SettingsSection> learningSections = [];
    private IReadOnlyList<NamedChoice> categories = [];

    /// <summary>Set when likes, the session type in use or its kinds change, so the list is rebuilt on return.</summary>
    private bool homeIsStale;

    public override async Task LoadAsync()
    {
        await ReloadStateAsync();
        stack = new PageStack(Theme);
        FillHome();
        var settingsButton = Ui.IconButton(Glyphs.Options, "Exercise Settings", (_, _) => stack.Push(CreateSettingsPage()), 36);
        stack.SetRoot(stack.CreatePage("Exercises", CreateScrollingPage(homeColumn, PageWidth), [settingsButton], showsBack: false));
        stack.Popped += RefreshHomeWhenBackOnIt;
        Content = stack.Host;
    }

    public override void HandleKey(KeyRoutedEventArgs args) => stack.HandleKey(args);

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
        var isBackOnTheList = !stack.CanGoBack;

        if (isBackOnTheList)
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
        catch (Exception error) when (error is EngineException or JsonException)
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

    private void FillHome()
    {
        homeColumn.Children.Clear();
        homeColumn.Children.Add(SessionTypesSection());
        homeColumn.Children.Add(DifficultCardsSection());
        homeColumn.Children.Add(JlptLevelsSection());

        if (FavoritesSection() is { } favorites)
        {
            homeColumn.Children.Add(favorites);
        }

        homeColumn.Children.Add(LibrarySection());
    }

    /// <summary>Every session type, the one Start Learning uses marked with a badge.</summary>
    private StackPanel SessionTypesSection()
    {
        var rows = profiles.Profiles.Select(profile =>
        {
            var badge = profile.Id == profiles.ActiveProfileId ? "Start Learning" : null;
            var focus = new SessionFocus(ProfileId: profile.Id);

            return (UIElement)ExerciseRows.LaunchRow(Theme, ExerciseIcons.SessionType(profile.Id), profile.Name, profile.Description, badge, () => Navigator.StartSession(focus: focus));
        });

        return ExerciseRows.Section(Theme, "Sessions", rows, $"Start Learning uses {ActiveSessionTypeName}. Change it in Exercise Settings.");
    }

    /// <summary>A session of one JLPT level, from N5 to N1.</summary>
    private StackPanel JlptLevelsSection()
    {
        var rows = ExerciseIcons.JlptLevelsEasiestFirst.Select(level =>
        {
            var focus = new SessionFocus(Level: level);

            return (UIElement)ExerciseRows.LaunchRow(Theme, ExerciseIcons.JlptLevel(level), $"JLPT N{level}", ExerciseIcons.JlptLevelDescription(level), null, () => Navigator.StartSession(focus: focus));
        });

        return ExerciseRows.Section(Theme, "JLPT", rows, $"Only the kanji of that level, new and known, in the mix of {ActiveSessionTypeName}.");
    }

    /// <summary>The liked exercises, or nothing when none is liked.</summary>
    private StackPanel? FavoritesSection()
    {
        var favorites = ExercisesForTheScript.Where(exercise => exercise.Preference == "like").ToList();

        if (favorites.Count == 0)
        {
            return null;
        }

        var rows = favorites.Select(exercise => (UIElement)ExerciseLaunchRow(exercise));

        return ExerciseRows.Section(Theme, "Favorites", rows, "Liked exercises come up more often in mixed sessions.");
    }

    /// <summary>One row per kind of exercise, each opening the page of that kind.</summary>
    private StackPanel LibrarySection()
    {
        var rows = new List<UIElement>();

        foreach (var category in categories)
        {
            var exerciseCount = ExercisesLikedFirst(category.Value).Count;

            if (exerciseCount == 0)
            {
                continue;
            }

            rows.Add(CategoryRow(category, exerciseCount));
        }

        return ExerciseRows.Section(Theme, "Library", rows, null);
    }

    private Button CategoryRow(NamedChoice category, int exerciseCount)
    {
        var count = ListRow.Detail(exerciseCount.ToString(CultureInfo.CurrentCulture), Theme);

        return ListRow.Create(Theme, category.Label, category.Description, ExerciseIcons.Category(category.Value), [count], () => stack.Push(CreateCategoryPage(category)));
    }

    /// <summary>One kind of exercise: a row that starts a session of all of them, then the exercises of the learning plan and the extra ones.</summary>
    private FrameworkElement CreateCategoryPage(NamedChoice category)
    {
        var focus = new SessionFocus(Category: category.Value);
        var practiceRow = ExerciseRows.LaunchRow(Theme, ExerciseIcons.Category(category.Value), $"Practice {category.Label}", category.Description, null, () => Navigator.StartSession(focus: focus));
        var column = Ui.Column(24, ListGroup.Box([practiceRow], Theme));
        var exercisesOfKind = ExercisesLikedFirst(category.Value);

        AddExerciseGroup(column, "Main exercises", exercisesOfKind.Where(exercise => exercise.IsCore),
            "Your sessions are made of these. A heart brings one up more often, a thumbs-down less often.");
        AddExerciseGroup(column, "Extra exercises", exercisesOfKind.Where(exercise => !exercise.IsCore),
            "Click one to practise only it. A heart brings it into your sessions too.");

        return SubPage(category.Label, column);
    }

    private void AddExerciseGroup(StackPanel column, string title, IEnumerable<ExerciseInfo> exercisesOfGroup, string note)
    {
        var rows = exercisesOfGroup.Select(exercise => (UIElement)ExerciseLaunchRow(exercise)).ToList();

        if (rows.Count > 0)
        {
            column.Children.Add(ExerciseRows.Section(Theme, title, rows, note));
        }
    }

    /// <summary>A page pushed over the list, with its own title and a Back button.</summary>
    private FrameworkElement SubPage(string title, UIElement content)
    {
        return stack.CreatePage(title, CreateScrollingPage(content, PageWidth));
    }

    /// <summary>One exercise: clicked, it starts a session of only it; beside it, the heart and the thumbs-down.</summary>
    private Grid ExerciseLaunchRow(ExerciseInfo exercise)
    {
        var focus = new SessionFocus(ExerciseId: exercise.Id);
        var startButton = ListRow.Create(Theme, exercise.Name, ExerciseRows.LaunchDetail(exercise), null, [], () => Navigator.StartSession(focus: focus), showsChevron: false);
        startButton.IsEnabled = exercise.CanBeHeard;
        AutomationProperties.SetName(startButton, $"Start {exercise.Name}");

        var like = new PreferenceButton(Theme, "\uE006", "\uE00B", "Like", Theme.ParseColor("#EC3C6C"));
        var dislike = new PreferenceButton(Theme, "\uE8E0", "\uE19E", "Dislike", Theme.Ink);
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
            catch (Exception error) when (error is EngineException or JsonException)
            {
                preference = previous;
                ShowPreference();
                await Navigator.ShowErrorAsync($"How you like “{exercise.Name}” could not be saved", error);
            }
        }

        like.Button.Click += (_, _) => _ = ChoosePreferenceAsync("like");
        dislike.Button.Click += (_, _) => _ = ChoosePreferenceAsync("dislike");
        ShowPreference();

        return ExerciseRows.WithButtonsAtTheEnd(startButton, like.Button, dislike.Button);
    }
}
