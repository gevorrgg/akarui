using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using Akarui.Shared.Protocol;
using Jint;
using Jint.Native;

namespace Akarui.Shared;

/// <summary>Where the engine bundle and the study material are.</summary>
public sealed record EngineFiles(string BundlePath, string ContentDirectory)
{
    /// <summary>The files copied next to the app by the build.</summary>
    public static EngineFiles NextToApp()
    {
        var baseDirectory = AppContext.BaseDirectory;
        var bundlePath = Path.Combine(baseDirectory, "Engine", "akarui-engine.js");
        var contentDirectory = Path.Combine(baseDirectory, "Content");

        return new EngineFiles(bundlePath, contentDirectory);
    }
}

public sealed class EngineException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>
/// The learning engine, running in Jint on a thread of its own so that the interface never waits for
/// it. Requests are handled one after another, and the progress changes of each are saved before
/// the next one starts.
/// </summary>
public sealed class EngineConnection : IDisposable
{
    private readonly BlockingCollection<Action> work = new();
    private readonly Thread worker;
    private readonly ProgressDatabase database;
    private readonly Func<long> readClock;
    private HomeState? homePage;
    private readonly Dictionary<string, DeckLibrary> lessonPages = [];
    private readonly Dictionary<(string Script, int Level, string Filter, bool SavedOnly), BrowseState> cardPages = [];
    private long libraryMinute;
    private Engine? javaScript;
    private JsValue handleFunction = JsValue.Undefined;
    private bool hasAudio;
    private bool needsReload;
    private long progressRevision;
    /// <summary>Incremented only for committed progress changes, not identity edits or page reads.</summary>
    public long ProgressRevision => Interlocked.Read(ref progressRevision);

    private EngineConnection(ProgressDatabase database, Func<long> readClock)
    {
        this.database = database;
        this.readClock = readClock;
        worker = new Thread(RunWork) { IsBackground = true, Name = "Akarui engine" };
        worker.Start();
    }

    /// <summary>Loads the engine and opens it with the saved progress.</summary>
    public static async Task<(EngineConnection Connection, HomeState Home)> StartAsync(
        EngineFiles files,
        ProgressDatabase database,
        bool hasAudio,
        TimeZoneInfo? timeZone = null,
        Func<long>? readClock = null)
    {
        var connection = await LoadAsync(files, database, timeZone ?? TimeZoneInfo.Local, readClock);

        try
        {
            var home = await connection.RunOnWorker(() => connection.OpenSavedProgress(hasAudio));

            return (connection, home);
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private HomeState OpenSavedProgress(bool audioAvailable)
    {
        var savedProgress = database.LoadProgress();
        var home = Handle("open", new
        {
            characters = savedProgress.Characters,
            words = savedProgress.Words,
            general = savedProgress.General,
            hasAudio = audioAvailable,
        });

        RefreshMinute();
        homePage = home.Deserialize<HomeState>(AkaruiJson.Options)
            ?? throw new EngineException("internal", "open returned nothing.");

        return homePage;
    }

    /// <summary>Loads the engine without opening it. Tests that replay recorded requests use this.</summary>
    public static async Task<EngineConnection> LoadAsync(EngineFiles files, ProgressDatabase database, TimeZoneInfo timeZone, Func<long>? readClock = null)
    {
        var clock = readClock ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        var connection = new EngineConnection(database, clock);
        await connection.RunOnWorker(() => connection.LoadEngine(files, timeZone));

        return connection;
    }

    private void LoadEngine(EngineFiles files, TimeZoneInfo timeZone)
    {
        var bundle = File.ReadAllText(files.BundlePath);

        javaScript = new Engine(options =>
        {
            options.TimeZone = timeZone;
            options.Strict();
            options.LimitRecursion(1000);
        });

        javaScript.Execute(bundle);
        javaScript.SetValue("readContentFile", new Func<string, string>(fileName => ReadContentFile(files.ContentDirectory, fileName)));
        javaScript.SetValue("readSavedReviews", new Func<string>(database.ReadReviewsAsJson));
        handleFunction = CreateHandle(javaScript);
    }

    private static JsValue CreateHandle(Engine runtime)
    {
        return runtime.Evaluate("AkaruiEngine.create({ readContent: readContentFile, readReviews: readSavedReviews })").Get("handle");
    }

    /// <summary>
    /// A rolled-back write leaves the learner and any session ahead of SQLite. Start a fresh learner
    /// before accepting more work. If opening fails too, the next request will try again.
    /// </summary>
    private void ReloadAfterFailedWrite()
    {
        handleFunction = CreateHandle(javaScript!);
        OpenSavedProgress(hasAudio);
        needsReload = false;
    }

    /// <summary>Only plain file names are read, and only from the content folder.</summary>
    private static string ReadContentFile(string contentDirectory, string fileName)
    {
        var isPlainFileName = fileName == Path.GetFileName(fileName) && fileName.EndsWith(".json", StringComparison.Ordinal);

        if (!isPlainFileName)
        {
            throw new ArgumentException($"\"{fileName}\" is not a content file.");
        }

        return File.ReadAllText(Path.Combine(contentDirectory, fileName));
    }

    /// <summary>Sends a request and returns its result, after its changes have been saved.</summary>
    public Task<JsonElement> SendAsync(string command, object? arguments = null)
    {
        return RunOnWorker(() => Handle(command, arguments));
    }

    public Task<Result> SendAsync<Result>(string command, object? arguments = null)
    {
        // Large question resources, progress charts and character details are decoded off the UI thread.
        return RunOnWorker(() => Handle(command, arguments).Deserialize<Result>(AkaruiJson.Options)
            ?? throw new EngineException("internal", $"{command} returned nothing."));
    }

    /// <summary>Opening the engine already describes Learn. Reuse that answer until progress, audio or the minute changes.</summary>
    public Task<HomeState> GetHomeAsync() => RunOnWorker(() =>
    {
        RefreshMinute();
        return homePage ??= Handle("home", null).Deserialize<HomeState>(AkaruiJson.Options)
            ?? throw new EngineException("internal", "home returned nothing.");
    });

    /// <summary>Opening Lessons and switching its script use the same complete library for that script.</summary>
    public Task<DeckLibrary> GetLessonsAsync(string script, string search = "") =>
        RunOnWorker(() => ReadLibraryPage("decks", new { script, search }, search, lessonPages, script));

    /// <summary>Opening Cards and switching back to a previous selection reuse the same tiles.</summary>
    public Task<BrowseState> GetCardsAsync(
        string script, int level, string filter, string search = "", bool savedOnly = false, int offset = 0)
    {
        var arguments = new { script, level, filter, search, savedOnly, offset, limit = CardBrowser.PageSize };
        if (offset > 0)
        {
            // Only the first unfiltered page belongs in the cache, never the entire dictionary.
            return SendAsync<BrowseState>("browse", arguments);
        }

        return RunOnWorker(() => ReadLibraryPage(
            "browse", arguments, search, cardPages, (script, level, filter, savedOnly)));
    }

    /// <summary>
    /// Keep only ordinary pages, never arbitrary searches. Even a cache hit goes through the worker:
    /// any preceding write must invalidate it first. Refresh at the minute boundary as strengths age.
    /// </summary>
    private Page ReadLibraryPage<Key, Page>(string command, object arguments, string search, Dictionary<Key, Page> pages, Key selection)
        where Key : notnull
        where Page : class
    {
        RefreshMinute();

        if (search.Length == 0 && pages.TryGetValue(selection, out var previous))
        {
            return previous;
        }

        var page = Handle(command, arguments).Deserialize<Page>(AkaruiJson.Options)
            ?? throw new EngineException("internal", $"{command} returned nothing.");

        if (search.Length == 0)
        {
            // Bound the many combinations of script, level, Saved and learning state.
            if (pages.Count >= 8) pages.Remove(pages.Keys.First());
            pages[selection] = page;
        }

        return page;
    }

    private void RefreshMinute()
    {
        var minute = readClock() / 60_000;
        if (minute != libraryMinute)
        {
            ClearLibraryPages();
            libraryMinute = minute;
        }
    }

    private void ClearLibraryPages()
    {
        homePage = null;
        lessonPages.Clear();
        cardPages.Clear();
    }

    /// <summary>For the shared test vectors: sends a complete request as it is.</summary>
    public Task<JsonElement> SendRawAsync(string requestJson)
    {
        return RunOnWorker(() => HandleRaw(requestJson));
    }

    private JsonElement Handle(string command, object? arguments)
    {
        var request = JsonSerializer.SerializeToNode(arguments ?? new { }, AkaruiJson.Options) as JsonObject ?? [];
        request["command"] = command;
        request["now"] = readClock();

        var response = HandleRaw(request.ToJsonString(), request);
        var isSuccessful = response.GetProperty("ok").GetBoolean();

        if (!isSuccessful)
        {
            var error = response.GetProperty("error");
            var code = error.GetProperty("code").GetString() ?? "internal";
            var message = error.GetProperty("message").GetString() ?? "The engine failed.";

            throw new EngineException(code, message);
        }

        return response.GetProperty("result");
    }

    /// <summary>Hands the request to the engine and saves the changes it reports. Returns the whole response.</summary>
    private JsonElement HandleRaw(string requestJson, JsonObject? request = null)
    {
        if (javaScript is null)
        {
            throw new InvalidOperationException("The engine has not been loaded.");
        }

        var responseJson = javaScript.Invoke(handleFunction, requestJson).AsString();

        using var document = JsonDocument.Parse(responseJson);
        var response = document.RootElement.Clone();

        var changes = response.GetProperty("changes");

        if (changes.GetArrayLength() > 0 && request?["command"]?.GetValue<string>() != "identity.save")
        {
            // The Saved filter only affects Cards. Neither the course nor any lesson row
            // displays bookmarks; refreshing them would rerank the entire plan unnecessarily.
            var onlyBookmarkChanged = request?["command"]?.GetValue<string>() == "marks.set"
                && request["field"]?.GetValue<string>() == "saved";
            if (onlyBookmarkChanged)
            {
                cardPages.Clear();
                homePage = null;
            }
            else
            {
                ClearLibraryPages();
            }
        }

        try
        {
            database.Apply(changes);
            if (changes.GetArrayLength() > 0 && request?["command"]?.GetValue<string>() != "identity.save")
            {
                Interlocked.Increment(ref progressRevision);
            }
        }
        catch
        {
            // These two writes never advance a session. Undo the edit without discarding
            // the current question, drawing or study plan when a transaction fails.
            needsReload = request?["command"]?.GetValue<string>() switch
            {
                "marks.set" => !TryRollback("marks.rollback"),
                "identity.save" => !TryRollback("identity.rollback"),
                _ => true,
            };
            throw;
        }

        if (response.GetProperty("ok").GetBoolean())
        {
            request ??= JsonNode.Parse(requestJson)!.AsObject();

            if (request["command"]!.GetValue<string>() is "open" or "audio.set")
            {
                ClearLibraryPages();
                hasAudio = request["hasAudio"]?.GetValueKind() == JsonValueKind.True;
            }
        }

        return response;
    }

    private bool TryRollback(string command)
    {
        try
        {
            var rollback = Handle(command, null);
            return rollback.GetProperty("rolledBack").GetBoolean();
        }
        catch (Exception)
        {
            // Fall back to the normal reload path and surface the original database error.
            return false;
        }
    }

    private Task<Result> RunOnWorker<Result>(Func<Result> action)
    {
        var completion = new TaskCompletionSource<Result>(TaskCreationOptions.RunContinuationsAsynchronously);

        work.Add(() =>
        {
            try
            {
                if (needsReload)
                {
                    ReloadAfterFailedWrite();
                }

                completion.SetResult(action());
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });

        return completion.Task;
    }

    private Task RunOnWorker(Action action)
    {
        return RunOnWorker(() =>
        {
            action();

            return true;
        });
    }

    private void RunWork()
    {
        foreach (var action in work.GetConsumingEnumerable())
        {
            action();
        }
    }

    public void Dispose()
    {
        work.CompleteAdding();
        worker.Join(TimeSpan.FromSeconds(5));
        javaScript?.Dispose();
        work.Dispose();
    }
}
