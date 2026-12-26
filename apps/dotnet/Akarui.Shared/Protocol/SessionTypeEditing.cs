using System.Text.Json;
using System.Text.Json.Nodes;

namespace Akarui.Shared.Protocol;

/// <summary>A labelled engine choice: a category of exercises with what it trains, a skill, a difficulty…</summary>
public sealed record NamedChoice(string Value, string Label, string Description = "");

/// <summary>The original mix for this session type. It is never part of the profile being edited.</summary>
public sealed record ProfileRecommendations(int RecallShare, IReadOnlyDictionary<string, int> CategoryShares);

/// <summary>
/// One session type as the pages edit it, kept as the JSON the engine sent so that fields a newer engine
/// adds survive an edit here. Every change is saved at once; the engine refuses anything a session
/// could not follow, and the pages then show what is really saved.
/// </summary>
public sealed class SessionTypeEditing
{
    private readonly EngineConnection engine;
    private readonly Action saved;
    private readonly Func<string, Exception, Task> failed;
    private readonly JsonElement choices;
    private JsonObject profile;

    /// <param name="failed">Shows what went wrong: a title and the error.</param>
    public SessionTypeEditing(EngineConnection engine, JsonElement detail, Action saved, Func<string, Exception, Task> failed)
    {
        this.engine = engine;
        this.saved = saved;
        this.failed = failed;
        profile = JsonNode.Parse(detail.GetProperty("profile").GetRawText())!.AsObject();
        Recommended = detail.TryGetProperty("recommended", out var recommended)
            ? recommended.Deserialize<ProfileRecommendations>(AkaruiJson.Options)
            : null;
        IsBuiltIn = detail.TryGetProperty("isBuiltIn", out var builtIn) && builtIn.GetBoolean();
        Categories = Read(detail.GetProperty("categories"));
        Skills = Read(detail.GetProperty("skills"));
        choices = detail.GetProperty("choices").Clone();
    }

    public bool IsBuiltIn { get; }
    public ProfileRecommendations? Recommended { get; }
    public IReadOnlyList<NamedChoice> Categories { get; }
    public IReadOnlyList<NamedChoice> Skills { get; }
    public string Id => Text("id", "");

    private static List<NamedChoice> Read(JsonElement list) =>
        list.Deserialize<List<NamedChoice>>(AkaruiJson.Options) ?? [];

    public IReadOnlyList<NamedChoice> Choices(string name) =>
        choices.TryGetProperty(name, out var list) ? Read(list) : [];

    public string Text(string key, string fallback) => profile[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : fallback;

    public int Number(string key, int fallback) => profile[key] is JsonValue value && value.TryGetValue<double>(out var number) ? (int)number : fallback;

    public bool Flag(string key) => profile[key] is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;

    public IReadOnlyList<string> Texts(string key) =>
        profile[key] is JsonArray array ? array.Select(item => item?.GetValue<string>() ?? "").Where(item => item.Length > 0).ToList() : [];

    private JsonNode? Entry(string objectKey, string key) => profile[objectKey] is JsonObject entries ? entries[key] : null;

    public int Share(string category) => Entry("categoryShares", category) is JsonValue value && value.TryGetValue<double>(out var share) ? (int)share : 0;

    public int TotalShare => profile["categoryShares"] is JsonObject shares
        ? shares.Sum(entry => entry.Value is JsonValue value && value.TryGetValue<double>(out var share) ? (int)share : 0)
        : 0;

    public bool IsEnabled(string exerciseId) => !Texts("disabledExerciseIds").Contains(exerciseId);

    public string Frequency(string exerciseId) => Entry("exerciseFrequencies", exerciseId) is JsonValue value && value.TryGetValue<string>(out var frequency) ? frequency : "normal";

    public int ExactCount(string exerciseId) => Entry("exactQuestionCounts", exerciseId) is JsonValue value && value.TryGetValue<double>(out var count) ? (int)count : 0;

    /// <summary>The largest shares, as a mix is read at a glance: "Writing 40% · Reading 30% · …".</summary>
    public string MixSummary()
    {
        var total = Math.Max(1, TotalShare);
        var largest = Categories.Select(category => (category.Label, Share: Share(category.Value)))
            .Where(entry => entry.Share > 0)
            .OrderByDescending(entry => entry.Share)
            .ToList();
        var shown = largest.Take(2).Select(entry => $"{entry.Label} {Math.Round(entry.Share * 100.0 / total, MidpointRounding.AwayFromZero)}%").ToList();

        if (largest.Count > 2)
        {
            shown.Add("…");
        }

        return string.Join(" · ", shown);
    }

    /// <summary>How much of a session a category takes, if its share were this.</summary>
    public string DescribeShare(string category, int share)
    {
        var total = TotalShare - Share(category) + share;

        return total > 0 ? $"{Math.Round(share * 100.0 / total, MidpointRounding.AwayFromZero)}%" : "0%";
    }

    public static void SetEntry(JsonObject profile, string objectKey, string key, JsonNode? value)
    {
        if (profile[objectKey] is not JsonObject entries)
        {
            entries = [];
            profile[objectKey] = entries;
        }

        entries[key] = value;
    }

    public static void SetEnabled(JsonObject profile, string exerciseId, bool isEnabled)
    {
        var disabled = profile["disabledExerciseIds"] is JsonArray array
            ? array.Select(item => item?.GetValue<string>() ?? "").Where(item => item.Length > 0 && item != exerciseId).ToList()
            : [];

        if (!isEnabled)
        {
            disabled.Add(exerciseId);
        }

        profile["disabledExerciseIds"] = new JsonArray(disabled.Select(item => JsonValue.Create(item)).ToArray<JsonNode?>());
    }

    public async Task SaveAsync(Action<JsonObject> change, string failure)
    {
        var changed = profile.DeepClone().AsObject();
        change(changed);

        try
        {
            var answer = await engine.SendAsync("profile.save", new { profile = changed });
            profile = JsonNode.Parse(answer.GetProperty("profile").GetRawText())!.AsObject();
            saved();
        }
        catch (Exception error) when (error is EngineException or JsonException)
        {
            await failed(failure, error);
        }
    }
}
