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
