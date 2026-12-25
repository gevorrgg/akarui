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
    private Engine? javaScript;
    private JsValue handleFunction = JsValue.Undefined;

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
        var savedProgress = await connection.RunOnWorker(database.LoadProgress);
        var home = await connection.SendAsync<HomeState>("open", new
        {
            characters = savedProgress.Characters,
            words = savedProgress.Words,
            general = savedProgress.General,
            hasAudio,
        });

        return (connection, home);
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
        javaScript.Execute("var akaruiEngine = AkaruiEngine.create({ readContent: readContentFile, readReviews: readSavedReviews });");
        handleFunction = javaScript.GetValue("akaruiEngine").Get("handle");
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

    public async Task<Result> SendAsync<Result>(string command, object? arguments = null)
    {
        var result = await SendAsync(command, arguments);

        return result.Deserialize<Result>(AkaruiJson.Options)
            ?? throw new EngineException("internal", $"{command} returned nothing.");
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

        var response = HandleRaw(request.ToJsonString());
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
    private JsonElement HandleRaw(string requestJson)
    {
        if (javaScript is null)
        {
            throw new InvalidOperationException("The engine has not been loaded.");
        }

        var responseJson = javaScript.Invoke(handleFunction, requestJson).AsString();

        using var document = JsonDocument.Parse(responseJson);
        var response = document.RootElement.Clone();
        database.Apply(response.GetProperty("changes"));

        return response;
    }

    private Task<Result> RunOnWorker<Result>(Func<Result> action)
    {
        var completion = new TaskCompletionSource<Result>(TaskCreationOptions.RunContinuationsAsynchronously);

        work.Add(() =>
        {
            try
            {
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
