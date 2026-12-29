using System.Text.Json;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Services;

/// <summary>
/// Everything the views share: the engine, the saved progress, the settings, the theme, speech and
/// the device's own preferences. Views ask it to do things; it keeps the settings and theme current.
/// </summary>
public sealed class AppState : IDisposable
{
    private readonly string preferencesPath;
    private bool deviceIsDark;

    private AppState(EngineConnection engine, ProgressDatabase database, string preferencesPath, DevicePreferences preferences, JapaneseSpeech speech)
    {
        Engine = engine;
        Identity = new LearnerIdentityStore(engine);
        Database = database;
        this.preferencesPath = preferencesPath;
        Preferences = preferences;
        Speech = speech;
    }

    public EngineConnection Engine { get; }
    public ProgressDatabase Database { get; }
    public DevicePreferences Preferences { get; private set; }
    public IntroductionSpeech Introduction { get; } = new();
    public JapaneseSpeech Speech { get; }
    public SoundEffects Effects { get; } = new();

    /// <summary>The reading library and history, opened the first time Reading is shown.</summary>
    public Akarui.Shared.Reading.ReadingState Reading { get; } = new(Path.Combine(DataFolder, "reading-history.sqlite"));
    public Settings Settings { get; private set; } = null!;
    /// <summary>The category shown in Cards, independent of the Lessons browser.</summary>
    public string LibraryScript { get; set; } = "kanji";

    /// <summary>Return from a test to the exact Cards selection, including an active search.</summary>
    public ExamCategory? LastCardSelection { get; set; }
    public int LastCardOffset { get; set; }

    /// <summary>Keep a separate tab and scroll position when the Lessons view is recreated.</summary>
    public LessonNavigation Lessons { get; } = new();

    public LearnerIdentityStore Identity { get; }
    public AvatarImage Avatar { get; } = new();
    public double ProfileScrollOffset { get; set; }
    public bool ShowStudyDays { get; set; }
    public Theme Theme { get; private set; } = null!;

    /// <summary>Raised after a change of colours, fonts or sizes, so that views can redraw.</summary>
    public event Action? AppearanceChanged;

    /// <summary>Raised after progress changed outside a session: an import, a sync, an erase.</summary>
    public event Action? ProgressReplaced;

    /// <summary>Where Akarui keeps its data: $XDG_DATA_HOME/akarui, usually ~/.local/share/akarui.</summary>
    public static string DataFolder => Path.Combine(DataRoot, "akarui");

    /// <summary>Where the app kept its data while it was called Fude.</summary>
    private static string FormerFolder => Path.Combine(DataRoot, "fude");

    private static string DataRoot
    {
        get
        {
            var dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            var hasDataHome = !string.IsNullOrEmpty(dataHome);
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            return hasDataHome ? dataHome! : Path.Combine(userProfile, ".local", "share");
        }
    }

    /// <summary>Creates the data folder, taking over the one of the app's former name the first time.</summary>
    public static void EnsureDataFolder()
    {
        FormerDataFolder.MoveIntoPlace(FormerFolder, DataFolder);
    }

    public static async Task<AppState> StartAsync(bool deviceIsDark)
    {
        EnsureDataFolder();
        var databasePath = Path.Combine(DataFolder, "progress.sqlite");
        var preferencesPath = Path.Combine(DataFolder, "device.json");

        var database = ProgressDatabase.Open(databasePath);
        var preferences = DevicePreferences.Load(preferencesPath);
        var speech = new JapaneseSpeech();
        var (engine, _) = await EngineConnection.StartAsync(EngineFiles.NextToApp(), database, speech.IsAvailable);

        var state = new AppState(engine, database, preferencesPath, preferences, speech)
        {
            deviceIsDark = deviceIsDark,
        };

        preferences.Save(preferencesPath);
        await state.ReloadSettingsAsync();
        await state.Identity.ReloadAsync();

        return state;
    }

    public async Task<HomeState> GetHomeAsync()
    {
        var home = await Engine.GetHomeAsync();

        // Finishing an alphabet can advance the course without a manual change in Learn.
        if (home.Script != Settings.Study.Script)
        {
            await ReloadSettingsAsync();
        }

        return home;
    }

    public async Task ReloadSettingsAsync()
    {
        var settingsState = await Engine.SendAsync<SettingsState>("settings");
        UseSettings(settingsState.Values);
    }

    /// <summary>Changes one setting through the engine, which checks it and saves it.</summary>
    public async Task ChangeSettingAsync(string group, string key, object value)
    {
        var updated = await Engine.SendAsync<SettingsValues>("settings.change", new { group, key, value });
        UseSettings(updated.Values);
    }

    private void UseSettings(Settings settings)
    {
        var previousSettings = Settings;
        var appearanceHasChanged = AppearanceChange.IsBetween(previousSettings, settings);

        if (previousSettings?.Study.Script != settings.Study.Script)
        {
            LibraryScript = settings.Study.Script;
        }

        Settings = settings;
        Theme = Theme.Create(settings, deviceIsDark);

        if (appearanceHasChanged)
        {
            AppearanceChanged?.Invoke();
        }
    }

    /// <summary>The desktop switched between light and dark.</summary>
    public void UseDeviceColorMode(bool isDark)
    {
        var isFollowingDevice = Settings.Appearance.ColorMode == "device";
        var hasChanged = deviceIsDark != isDark;
        deviceIsDark = isDark;

        if (isFollowingDevice && hasChanged)
        {
            Theme = Theme.Create(Settings, deviceIsDark);
            AppearanceChanged?.Invoke();
        }
    }

    public void SavePreferences(DevicePreferences preferences)
    {
        Preferences = preferences;
        preferences.Save(preferencesPath);
    }

    public void AnnounceReplacedProgress() => ProgressReplaced?.Invoke();

    // Sound

    /// <summary>Says Japanese text with the learner's speed, repetitions and voice.</summary>
    public void Say(string text)
    {
        Introduction.Cancel();
        var sound = Settings.Sound;
        _ = Speech.SpeakAsync(text, sound.Speed, sound.Repetitions, sound.VoiceName);
    }

    /// <summary>Slower than usual, once, for "listen again slowly".</summary>
    public void SaySlowly(string text)
    {
        Introduction.Cancel();
        var slowSpeed = Settings.Sound.Speed * 0.7;
        _ = Speech.SpeakAsync(text, slowSpeed, 1, Settings.Sound.VoiceName);
    }

    /// <summary>For speech the engine asks for: only when the learner wants it to play by itself.</summary>
    public void SayIfAutomatic(string? text)
    {
        var shouldSpeak = text is not null && Settings.Sound.PlaysAutomatically;

        if (shouldSpeak)
        {
            Say(text!);
        }
    }

    public void PlayEffect(string? effectName)
    {
        if (effectName is not null)
        {
            Effects.Play(effectName);
        }
    }

    // Data

    public async Task<SyncResult?> SyncIfConfiguredAsync()
    {
        if (!Preferences.HasSyncFolder)
        {
            return null;
        }

        var result = await FolderSync.SyncAsync(Engine, Preferences.SyncFolder, Preferences.DeviceId, async () =>
        {
            await Identity.ReloadAsync();
            await ReloadSettingsAsync();
            AnnounceReplacedProgress();
        });
        SavePreferences(Preferences with { LastSyncedAt = DateTimeOffset.Now });

        return result;
    }

    public async Task<JsonElement> SendAsync(string command, object? arguments = null) => await Engine.SendAsync(command, arguments);

    public void Dispose()
    {
        Speech.Dispose();
        Effects.Dispose();
        Reading.Dispose();
        Engine.Dispose();
        Database.Dispose();
    }
}
