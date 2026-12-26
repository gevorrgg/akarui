using System.Globalization;

namespace Akarui.Shared.Protocol;

/// <summary>
/// The rules of a setting shown as a slider, the same on every desktop: how its value reads beside
/// the slider, and which value is saved when the learner lets go of it.
/// </summary>
public static class SliderSetting
{
    /// <summary>The engine's recommendation, in the same units as the value beside the slider.</summary>
    public static string? RecommendationText(SettingControl control, CultureInfo? culture = null) =>
        control.Recommended is double value ? $"Recommended: {ValueText(control, value, culture)}" : null;

    /// <summary>Profile recommendations are whole percentages of the original mix, not the edited mix.</summary>
    public static string? ShareRecommendationText(int? share) =>
        share is int value ? $"Recommended: {value}%" : null;

    /// <summary>
    /// The value as the learner reads it beside the slider: "80%", "1.2×" or "15".
    /// </summary>
    /// <param name="control">The slider's description from the engine; its format says how to read the value.</param>
    /// <param name="value">Where the slider stands.</param>
    /// <param name="culture">The culture for the decimal point of a speed; the current culture when left out.</param>
    public static string ValueText(SettingControl control, double value, CultureInfo? culture = null)
    {
        var numberCulture = culture ?? CultureInfo.CurrentCulture;

        return control.Format switch
        {
            "percent" => $"{Math.Round(value * 100)}%",
            "speed" => $"{value.ToString("0.0", numberCulture)}×",
            _ => $"{Math.Round(value)}",
        };
    }

    /// <summary>
    /// The value to save once the learner lets go: where the slider stands, moved to the nearest
    /// step, as a whole number when the steps are whole.
    /// </summary>
    /// <param name="control">The slider's description from the engine, with its step.</param>
    /// <param name="movedTo">Where the slider stands now.</param>
    /// <param name="saved">The value saved before.</param>
    /// <returns>An int or a double to save, or null when the slider is back on the saved step.</returns>
    public static object? ValueToSave(SettingControl control, double movedTo, double saved)
    {
        var step = control.Step ?? 1;
        var nearestStep = Math.Round(movedTo / step) * step;
        var hasChanged = Math.Abs(saved - nearestStep) > step / 2;

        if (!hasChanged)
        {
            return null;
        }

        var stepsAreWhole = step >= 1;

        if (stepsAreWhole)
        {
            return (int)Math.Round(nearestStep);
        }

        return Math.Round(nearestStep, 2);
    }
}
