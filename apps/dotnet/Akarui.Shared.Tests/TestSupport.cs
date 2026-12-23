using System.Text.Json;
using Akarui.Shared;

namespace Akarui.Shared.Tests;

public sealed class ScratchDirectory : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"akarui-test-{Guid.NewGuid():N}");

    public ScratchDirectory()
    {
        Directory.CreateDirectory(Path);
    }

    public string PathOf(string fileName) => System.IO.Path.Combine(Path, fileName);

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // A file may still be open on Windows; the temporary folder is cleaned up eventually.
        }
    }
}

public static class EngineTestSetup
{
    public static readonly long ScenarioStart = new DateTimeOffset(2026, 1, 5, 9, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

    /// <summary>The engine with the shared test vectors' time zone, for requests that bring their own "open".</summary>
    public static async Task<EngineConnection> LoadWithoutOpeningAsync(ProgressDatabase database)
    {
        return await EngineConnection.LoadAsync(EngineFiles.NextToApp(), database, TimeZoneInfo.Utc, () => ScenarioStart);
    }

    public static async Task<(EngineConnection Engine, Protocol.HomeState Home)> StartAsync(ProgressDatabase database, Func<long> clock)
    {
        return await EngineConnection.StartAsync(EngineFiles.NextToApp(), database, hasAudio: true, TimeZoneInfo.Utc, clock);
    }
}

/// <summary>Compares two JSON values, allowing numbers to differ slightly in their last digits.</summary>
public static class JsonComparison
{
    public static string? FindDifference(JsonElement expected, JsonElement actual, double relativeTolerance, string path)
    {
        if (expected.ValueKind != actual.ValueKind)
        {
            return $"{path}: expected {expected.ValueKind}, got {actual.ValueKind}";
        }

        switch (expected.ValueKind)
        {
            case JsonValueKind.Object:
                return FindObjectDifference(expected, actual, relativeTolerance, path);
            case JsonValueKind.Array:
                return FindArrayDifference(expected, actual, relativeTolerance, path);
            case JsonValueKind.Number:
                return FindNumberDifference(expected.GetDouble(), actual.GetDouble(), relativeTolerance, path);
            case JsonValueKind.String when ContainsJson(expected.GetString()!):
                return FindEmbeddedJsonDifference(expected.GetString()!, actual.GetString()!, relativeTolerance, path);
            default:
                var isEqual = expected.GetRawText() == actual.GetRawText();

                return isEqual ? null : $"{path}: expected {expected.GetRawText()}, got {actual.GetRawText()}";
        }
    }

    private static string? FindObjectDifference(JsonElement expected, JsonElement actual, double relativeTolerance, string path)
    {
        var expectedNames = expected.EnumerateObject().Select(property => property.Name).ToHashSet();
        var actualNames = actual.EnumerateObject().Select(property => property.Name).ToHashSet();

        if (!expectedNames.SetEquals(actualNames))
        {
            var missing = string.Join(", ", expectedNames.Except(actualNames));
            var extra = string.Join(", ", actualNames.Except(expectedNames));

            return $"{path}: missing [{missing}], extra [{extra}]";
        }

        foreach (var property in expected.EnumerateObject())
        {
            var difference = FindDifference(property.Value, actual.GetProperty(property.Name), relativeTolerance, $"{path}.{property.Name}");

            if (difference is not null)
            {
                return difference;
            }
        }

        return null;
    }

    private static string? FindArrayDifference(JsonElement expected, JsonElement actual, double relativeTolerance, string path)
    {
        var expectedLength = expected.GetArrayLength();

        if (expectedLength != actual.GetArrayLength())
        {
            return $"{path}: expected {expectedLength} items, got {actual.GetArrayLength()}";
        }

        for (var index = 0; index < expectedLength; index++)
        {
            var difference = FindDifference(expected[index], actual[index], relativeTolerance, $"{path}[{index}]");

            if (difference is not null)
            {
                return difference;
            }
        }

        return null;
    }

    /// <summary>A backup is JSON inside a string. Its numbers may differ in the last digit like any other.</summary>
    private static bool ContainsJson(string text)
    {
        var looksLikeJson = text.StartsWith('{') || text.StartsWith('[');

        if (!looksLikeJson)
        {
            return false;
        }

        try
        {
            using var _ = JsonDocument.Parse(text);

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? FindEmbeddedJsonDifference(string expected, string actual, double relativeTolerance, string path)
    {
        using var expectedDocument = JsonDocument.Parse(expected);
        using var actualDocument = JsonDocument.Parse(actual);

        return FindDifference(expectedDocument.RootElement, actualDocument.RootElement, relativeTolerance, $"{path}(json)");
    }

    private static string? FindNumberDifference(double expected, double actual, double relativeTolerance, string path)
    {
        var allowedDifference = Math.Max(Math.Abs(expected), 1) * relativeTolerance;
        var isCloseEnough = Math.Abs(expected - actual) <= allowedDifference;

        return isCloseEnough ? null : $"{path}: expected {expected}, got {actual}";
    }
}
