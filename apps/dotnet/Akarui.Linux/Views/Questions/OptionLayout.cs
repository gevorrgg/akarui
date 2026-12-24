using System.Diagnostics;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>Arranges options: big characters in a grid, short answers in two columns, long ones in one.</summary>
public static class OptionLayout
{
    public static Gtk.Widget Arrange(IReadOnlyList<OptionButton> buttons, IReadOnlyList<AnswerOption> options, bool usesGrid)
    {
        var usesCharacters = options.All(option => option.Style == "character");

        if (usesGrid || usesCharacters)
        {
            var flow = Ui.WrappingRow(10, centersLines: true);

            foreach (var button in buttons)
            {
                button.Button.SetHexpand(false);
                flow.Append(button.Button);
            }

            return flow;
        }

        var isShort = options.All(option => option.Label.Length <= 14);
        var columnCount = isShort ? 2 : 1;

        return CreateColumns(buttons, columnCount);
    }

    private static Gtk.Grid CreateColumns(IReadOnlyList<OptionButton> buttons, int columnCount)
    {
        var grid = Gtk.Grid.New();
        grid.SetColumnSpacing(10);
        grid.SetRowSpacing(10);
        grid.SetColumnHomogeneous(true);

        for (var index = 0; index < buttons.Count; index++)
        {
            var row = index / columnCount;
            var column = index % columnCount;
            grid.Attach(buttons[index].Button, column, row, 1, 1);
        }

        return grid;
    }
}
