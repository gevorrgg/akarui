using System.Text.Json;

namespace Akarui.Shared.Protocol;

/// <summary>
/// How hearts and thumbs-down shape the automatic choice of exercises, as saved in the settings
/// under "exercises".
/// </summary>
/// <param name="FavorsLiked">Whether liked exercises come more often.</param>
/// <param name="DislikedHandling">"less" when disliked exercises come less often, "exclude" when never automatically.</param>
public sealed record LikingRules(bool FavorsLiked, string DislikedHandling)
{
    /// <summary>What a learner who never changed them has: liked ones favoured, disliked ones less often.</summary>
    public static readonly LikingRules Default = new(FavorsLiked: true, DislikedHandling: "less");

    /// <summary>Reads the rules from the settings values, filling in the defaults for anything not saved.</summary>
    /// <param name="settingsValues">The "values" object the engine's "settings" request returns.</param>
    public static LikingRules FromSettingsValues(JsonElement settingsValues)
    {
        var hasExerciseValues = settingsValues.TryGetProperty("exercises", out var exerciseValues)
            && exerciseValues.ValueKind == JsonValueKind.Object;

        if (!hasExerciseValues)
        {
            return Default;
        }

        var favorsLiked = !exerciseValues.TryGetProperty("favorsLiked", out var favors) || favors.GetBoolean();
        var dislikedHandling = exerciseValues.TryGetProperty("dislikedHandling", out var handling)
            ? handling.GetString() ?? Default.DislikedHandling
            : Default.DislikedHandling;

        return new LikingRules(favorsLiked, dislikedHandling);
    }
}
