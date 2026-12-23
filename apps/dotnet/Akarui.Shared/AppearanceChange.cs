using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>
/// Whether a change of settings changes how pages look: colours, fonts, sizes, spacing,
/// animations or the size of the writing pad. Only then do the apps redraw the page, so that
/// changing anything else (daily limits, sound, levels) never makes the screen flash.
/// </summary>
public static class AppearanceChange
{
    public static bool IsBetween(Settings? before, Settings after)
    {
        if (before is null)
        {
            return false;
        }

        var appearanceDiffers = before.Appearance != after.Appearance;
        var canvasSizeDiffers = before.Drawing.CanvasSize != after.Drawing.CanvasSize;

        return appearanceDiffers || canvasSizeDiffers;
    }
}
