using System.Globalization;
using Akarui.Shared.Protocol;
using Xunit;

namespace Akarui.Shared.Tests;

public sealed class SliderSettingTests
{
    private static SettingControl Slider(double step, string? format = null)
    {
        return new SettingControl("slider", null, null, 0, 100, step, format);
    }

    [Fact]
    public void ValuesReadInTheirFormat()
    {
        Assert.Equal("85%", SliderSetting.ValueText(Slider(0.01, "percent"), 0.85));
        Assert.Equal("1.2×", SliderSetting.ValueText(Slider(0.1, "speed"), 1.2, CultureInfo.InvariantCulture));
        Assert.Equal("15", SliderSetting.ValueText(Slider(1), 15.4));
    }

    [Fact]
    public void RecommendationsUseTheSameUnitsAsTheSlider()
    {
        Assert.Null(SliderSetting.RecommendationText(Slider(1)));
        Assert.Equal("Recommended: 15", SliderSetting.RecommendationText(Slider(1) with { Recommended = 15 }));
        var speed = Slider(0.1, "speed") with { Recommended = 1.2 };
        Assert.Equal("Recommended: 1.2×", SliderSetting.RecommendationText(speed, CultureInfo.InvariantCulture));
        Assert.Equal("Recommended: 0%", SliderSetting.ShareRecommendationText(0));
    }

    [Fact]
    public async Task RecommendationsDoNotFollowChangesToTheSettingOrSessionMix()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        await engine.SendAsync("settings.change", new { group = "study", key = "desiredRetention", value = 0.85 });
        var settings = await engine.SendAsync<SettingsState>("settings");
        var sliders = settings.Sections.SelectMany(section => section.Settings).Where(setting => setting.Control.Type == "slider").ToList();
        Assert.All(sliders, setting => Assert.NotNull(setting.Control.Recommended));
        var retention = Assert.Single(sliders, setting => setting.Key == "desiredRetention").Control;
        Assert.Equal("85%", SliderSetting.ValueText(retention, settings.Values.Study.DesiredRetention));
        Assert.Equal("Recommended: 90%", SliderSetting.RecommendationText(retention));

        var detail = await engine.SendAsync("profile.get", new { id = "writer" });
        var sessionType = new SessionTypeEditing(engine, detail, () => { }, (_, error) => Task.FromException(error));
        await sessionType.SaveAsync(profile =>
        {
            profile["recallShare"] = 20;
            SessionTypeEditing.SetEntry(profile, "categoryShares", "writing", 25);
        }, "Could not save the mix");
        var updated = await engine.SendAsync("profile.get", new { id = sessionType.Id });
        Assert.False(updated.GetProperty("profile").TryGetProperty("recommended", out _));
        var edited = new SessionTypeEditing(engine, updated, () => { }, (_, error) => Task.FromException(error));
        Assert.Equal(20, edited.Number("recallShare", 0));
        Assert.Equal("50%", edited.DescribeShare("writing", edited.Share("writing")));
        Assert.Equal("Recommended: 60%", SliderSetting.ShareRecommendationText(edited.Recommended?.RecallShare));
        Assert.Equal("Recommended: 75%", SliderSetting.ShareRecommendationText(edited.Recommended?.CategoryShares["writing"]));
    }

    [Fact]
    public void WholeStepsAreSavedAsWholeNumbers()
    {
        Assert.Equal(20, SliderSetting.ValueToSave(Slider(1), 19.7, 10));
    }

    [Fact]
    public void FineStepsAreSavedRoundedToTheStep()
    {
        Assert.Equal(0.9, SliderSetting.ValueToSave(Slider(0.1), 0.88, 1.0));
    }

    [Fact]
    public void NothingIsSavedWhenTheSliderIsBackOnTheSavedStep()
    {
        Assert.Null(SliderSetting.ValueToSave(Slider(1), 10.3, 10));
    }
}
