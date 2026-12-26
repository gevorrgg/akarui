using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Akarui.Windows.Views;

/// <summary>Kanji drawn by how well they are known: green when learned, the accent while learning.</summary>
public static class KanjiTiles
{
    public static global::Windows.UI.Color? StateColor(string state, Theme theme) => state switch
    {
        "learned" => theme.Good,
        "learning" => Theme.Mix(theme.Accent, theme.Surface, 0.45),
        _ => null,
    };

    /// <summary>A small tile in a deck's peek.</summary>
    public static Border Peek(DeckKanji kanji, Theme theme)
    {
        var color = StateColor(kanji.State, theme);
        var symbol = Ui.Japanese(kanji.Symbol, theme, 22);
        symbol.HorizontalAlignment = HorizontalAlignment.Center;
        symbol.VerticalAlignment = VerticalAlignment.Center;
        symbol.TextWrapping = TextWrapping.NoWrap;

        return new Border
        {
            Child = symbol,
            MinWidth = 40,
            Padding = new Thickness(4, 0, 4, 0),
            Height = 40,
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(theme.Ghost) { Opacity = 0.5 },
            BorderBrush = color is { } stroke ? new SolidColorBrush(stroke) : null,
            BorderThickness = new Thickness(color is null ? 0 : 1.5),
        };
    }
}
