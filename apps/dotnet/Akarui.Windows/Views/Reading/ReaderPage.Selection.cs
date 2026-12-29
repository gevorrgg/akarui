using Akarui.Shared.Reading;
using Akarui.Windows.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Views.Reading;

/// <summary>The selection stays visible below the scroller, not over the words being selected.</summary>
public sealed partial class ReaderPage
{
    private readonly ReaderSelection selection = new();
    private readonly Grid selectionBar = new() { Margin = new Thickness(20, 8, 20, 12), ColumnSpacing = 12, Visibility = Visibility.Collapsed };

    private HyperlinkButton CreateSelectionButton()
    {
        selectionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        selectionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var button = Ui.TextButton("Select text", (_, _) =>
        {
            if (document is null) return;
            selection.Begin();
            ShowSelection();
        });
        ToolTipService.SetToolTip(button, "Select a passage, or right-click a word to translate its sentence");
        return button;
    }

    private void CloseSelection()
    {
        selection.Close();
        ShowSelection();
    }

    private void ShowSelection()
    {
        foreach (var paragraph in paragraphs)
        {
            paragraph?.ShowSelection(selection.Range);
        }

        selectionBar.Children.Clear();
        selectionBar.Visibility = selection.IsActive ? Visibility.Visible : Visibility.Collapsed;
        if (!selection.IsActive || document is null) return;

        var lines = Ui.Column(4, Ui.Muted(selection.Hint, Theme, Ui.CaptionSize));
        if (selection.Range is { } range)
        {
            lines.Children.Add(Ui.Japanese(document.Passages.Text(range), Theme, 17));
            lines.Children.Add(Ui.Text(document.Passages.Translation(range) ?? ReadingPassages.Unavailable, Theme));
        }

        var scroll = new ScrollViewer { MaxHeight = 160, Content = lines, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        selectionBar.Children.Add(scroll);
        var done = Ui.TextButton("Done", (_, _) => CloseSelection());
        Grid.SetColumn(done, 1);
        selectionBar.Children.Add(done);
    }
}
