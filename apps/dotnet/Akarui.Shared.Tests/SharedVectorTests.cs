using System.Text.Json;
using Akarui.Shared;
using Xunit;

namespace Akarui.Shared.Tests;

/// <summary>
/// Replays spec/vectors/study-scenario.json, recorded with the reference engine in Node, through
/// Jint. Every response must match: the same learning history gives the same scheduling on every
/// platform.
/// </summary>
public sealed class SharedVectorTests
{
    private const double RelativeTolerance = 1e-9;

    [Fact]
    public async Task EveryResponseMatchesTheReferenceEngine()
    {
        var vectorsPath = Path.Combine(AppContext.BaseDirectory, "Vectors", "study-scenario.json");
        using var vectors = JsonDocument.Parse(await File.ReadAllTextAsync(vectorsPath, TestContext.Current.CancellationToken));
        var exchanges = vectors.RootElement.GetProperty("exchanges").EnumerateArray().ToList();

        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        using var engine = await EngineTestSetup.LoadWithoutOpeningAsync(database);

        for (var index = 0; index < exchanges.Count; index++)
        {
            var request = exchanges[index].GetProperty("request");
            var expected = exchanges[index].GetProperty("response");
            var actual = await engine.SendRawAsync(request.GetRawText());
            var command = request.GetProperty("command").GetString();
            var difference = JsonComparison.FindDifference(expected, actual, RelativeTolerance, "response");

            Assert.True(difference is null, $"Exchange {index} ({command}) differs: {difference}");
        }

        // Introductory checks are deliberately ungraded. Verify persistence against the
        // reference writes rather than assuming a fixed ratio of questions to reviews.
        var expectedReviews = exchanges.SelectMany(exchange =>
                exchange.GetProperty("response").GetProperty("changes").EnumerateArray())
            .Where(change => change.GetProperty("kind").GetString() == "add-reviews")
            .Sum(change => change.GetProperty("reviews").GetArrayLength());
        Assert.True(expectedReviews > 0);
        Assert.Equal(expectedReviews, database.CountReviews());
    }
}
