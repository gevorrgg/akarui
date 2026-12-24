using System.Diagnostics;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Akarui.Windows.Views.Questions;

/// <summary>Arranges options: big characters in a grid, short answers in two columns, long ones in one.</summary>
public static class OptionLayout
{
    public static Panel Arrange(IReadOnlyList<OptionButton> buttons, IReadOnlyList<AnswerOption> options, bool usesGrid)
    {
        var usesCharacters = options.All(option => option.Style == "character");

        if (usesGrid || usesCharacters)
        {
            var grid = new WrapPanel { Spacing = 10, CentersLines = true };

            foreach (var button in buttons)
            {
                grid.Children.Add(button);
            }

            return grid;
        }

        var isShort = options.All(option => option.Label.Length <= 14);
        var columnCount = isShort ? 2 : 1;

        return CreateColumns(buttons, columnCount);
    }

    private static Grid CreateColumns(IReadOnlyList<OptionButton> buttons, int columnCount)
    {
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };

        for (var column = 0; column < columnCount; column++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        var rowCount = (int)Math.Ceiling(buttons.Count / (double)columnCount);

        for (var row = 0; row < rowCount; row++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        for (var index = 0; index < buttons.Count; index++)
        {
            Grid.SetRow(buttons[index], index / columnCount);
            Grid.SetColumn(buttons[index], index % columnCount);
            grid.Children.Add(buttons[index]);
        }

        return grid;
    }
}
