using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Controls;

/// <summary>A drawing that helps to remember a kanji, with the strokes of the kanji on top of it.</summary>
public static class KanjiPictureView
{
    private const double OutlineWidth = 1.4;

    public static Gtk.DrawingArea Create(string symbol, PicturePresentation picture, Theme theme, double size)
    {
        var canvas = new StrokeCanvas(size);

        foreach (var shape in picture.Shapes)
        {
            canvas.AddShape(shape.Path, theme.Accent, shape.IsFilled ? theme.AccentSoft : null, OutlineWidth);
        }

        foreach (var stroke in picture.Strokes)
        {
            canvas.AddShape(stroke, theme.Ink, fill: null, Theme.ModelStrokeWidth);
        }

        canvas.Area.SetTooltipText($"{symbol}. {picture.Hint}");

        return canvas.Area;
    }
}
