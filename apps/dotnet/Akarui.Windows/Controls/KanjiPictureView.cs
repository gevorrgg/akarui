using Akarui.Shared.Protocol;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml.Automation;

namespace Akarui.Windows.Controls;

/// <summary>A drawing that helps to remember a kanji, with the strokes of the kanji on top of it.</summary>
public static class KanjiPictureView
{
    private const double OutlineWidth = 1.4;

    public static StrokeCanvas Create(string symbol, PicturePresentation picture, Theme theme, double size)
    {
        var canvas = new StrokeCanvas(theme, size);

        foreach (var shape in picture.Shapes)
        {
            canvas.AddShape(shape.Path, theme.Accent, shape.IsFilled ? theme.AccentSoft : null, OutlineWidth);
        }

        foreach (var stroke in picture.Strokes)
        {
            canvas.AddStroke(stroke, theme.Ink);
        }

        AutomationProperties.SetName(canvas, $"{symbol}. Picture: {picture.Hint}");

        return canvas;
    }
}
