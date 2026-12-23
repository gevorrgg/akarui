using Akarui.Shared;
using Akarui.Shared.Protocol;
using Xunit;

namespace Akarui.Shared.Tests;

public sealed partial class TextAndPathTests
{
    [Fact]
    public void FuriganaMarkupKeepsReadingsAndTheTarget()
    {
        var segments = FuriganaMarkup.Parse("{食|た}べ[{物|もの}]です");

        FuriganaSegment[] expected =
        [
            new("食", "た", false),
            new("べ", null, false),
            new("物", "もの", true),
            new("です", null, false),
        ];

        Assert.Equal(expected, segments);
    }

    [Fact]
    public void RelativeCurvesBecomeAbsolute()
    {
        // The first stroke of 一 in KanjiVG.
        var commands = SvgPath.Parse("M11,54.25c3.75,0.75,6.5,1,12.5,0.25");

        Assert.Equal(2, commands.Count);
        Assert.Equal(new PathCommand(PathCommandKind.MoveTo, 11, 54.25), commands[0]);

        var curve = commands[1];
        Assert.Equal(PathCommandKind.CurveTo, curve.Kind);
        Assert.Equal(14.75, curve.X1, 9);
        Assert.Equal(55, curve.Y1, 9);
        Assert.Equal(17.5, curve.X2, 9);
        Assert.Equal(55.25, curve.Y2, 9);
        Assert.Equal(23.5, curve.X, 9);
        Assert.Equal(54.5, curve.Y, 9);
    }

    [Fact]
    public void SmoothCurvesMirrorThePreviousControlPoint()
    {
        var commands = SvgPath.Parse("M0,0C0,10 10,10 10,0s10,-10 10,0");

        var smooth = commands[2];
        Assert.Equal(10, smooth.X1, 9);
        Assert.Equal(-10, smooth.Y1, 9);
        Assert.Equal(20, smooth.X2, 9);
        Assert.Equal(-10, smooth.Y2, 9);
        Assert.Equal(20, smooth.X, 9);
        Assert.Equal(0, smooth.Y, 9);
    }

    [Fact]
    public void NumbersMayRunTogetherWithoutSeparators()
    {
        var commands = SvgPath.Parse("M1.5-2.5l.5.5-1e1,0");

        Assert.Equal(new PathCommand(PathCommandKind.MoveTo, 1.5, -2.5), commands[0]);
        Assert.Equal(new PathCommand(PathCommandKind.LineTo, 2, -2), commands[1]);
        Assert.Equal(new PathCommand(PathCommandKind.LineTo, -8, -2), commands[2]);
    }

    [Fact]
    public void EveryStrokeInTheContentCanBeRead()
    {
        var contentFolder = Path.Combine(AppContext.BaseDirectory, "Content");
        var pathCount = 0;

        foreach (var contentFile in Directory.GetFiles(contentFolder, "*.json"))
        {
            using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(contentFile));

            foreach (var path in EnumeratePathTexts(document.RootElement))
            {
                var commands = SvgPath.Parse(path);
                Assert.Equal(PathCommandKind.MoveTo, commands[0].Kind);
                pathCount++;
            }
        }

        Assert.True(pathCount > 1000);
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^[Mm]-?[\d.]+[ ,-]?-?[\d.]+[A-Za-z]")]
    private static partial System.Text.RegularExpressions.Regex PathDataPattern();

    /// <summary>Every string that looks like SVG path data, wherever it is in the file.</summary>
    private static IEnumerable<string> EnumeratePathTexts(System.Text.Json.JsonElement element)
    {
        switch (element.ValueKind)
        {
            case System.Text.Json.JsonValueKind.String:
                var text = element.GetString()!;
                var looksLikePath = PathDataPattern().IsMatch(text);

                if (looksLikePath)
                {
                    yield return text;
                }

                break;

            case System.Text.Json.JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    foreach (var path in EnumeratePathTexts(item))
                    {
                        yield return path;
                    }
                }

                break;

            case System.Text.Json.JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    foreach (var path in EnumeratePathTexts(property.Value))
                    {
                        yield return path;
                    }
                }

                break;
        }
    }
}
