using System.Text.RegularExpressions;
using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>Reads the furigana markup of the content files: "{食|た}べ[{物|もの}]".</summary>
public static partial class FuriganaMarkup
{
    [GeneratedRegex(@"\{([^|]+)\|([^}]+)\}|[\[\]]|[^{}\[\]]+")]
    private static partial Regex TokenPattern();

    public static List<FuriganaSegment> Parse(string markup)
    {
        var segments = new List<FuriganaSegment>();
        var isTarget = false;

        foreach (Match token in TokenPattern().Matches(markup))
        {
            var isBracket = token.Value is "[" or "]";

            if (isBracket)
            {
                isTarget = token.Value == "[";
                continue;
            }

            var hasReading = token.Groups[1].Success;
            var segment = hasReading
                ? new FuriganaSegment(token.Groups[1].Value, token.Groups[2].Value, isTarget)
                : new FuriganaSegment(token.Value, null, isTarget);
            segments.Add(segment);
        }

        return segments;
    }
}
