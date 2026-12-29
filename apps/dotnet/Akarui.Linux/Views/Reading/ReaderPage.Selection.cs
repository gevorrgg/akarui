using Akarui.Linux.Controls;
using Akarui.Shared.Reading;

namespace Akarui.Linux.Views.Reading;

/// <summary>The selection stays visible below the scroller, not over the words being selected.</summary>
public sealed partial class ReaderPage
{
    private readonly ReaderSelection selection = new();
    private readonly Gtk.Box selectionBar = Ui.Row(12);

    private Gtk.Button CreateSelectionButton()
    {
        selectionBar.SetVisible(false);
        selectionBar.SetMarginTop(8);
        selectionBar.SetMarginBottom(12);
        selectionBar.SetMarginStart(20);
        selectionBar.SetMarginEnd(20);
        var button = Ui.TextButton("Select text", () =>
        {
            if (document is null) return;
            selection.Begin();
            ShowSelection();
        });
        button.SetTooltipText("Select a passage, or right-click a word to translate its sentence");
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

        Ui.RemoveAllChildren(selectionBar);
        selectionBar.SetVisible(selection.IsActive);
        if (!selection.IsActive || document is null) return;

        var lines = Ui.Column(4, Ui.Muted(selection.Hint, "caption-text"));
        if (selection.Range is { } range)
        {
            var original = Ui.Japanese(document.Passages.Text(range), Theme, 17);
            original.SetXalign(0);
            lines.Append(original);
            lines.Append(Ui.Text(document.Passages.Translation(range) ?? ReadingPassages.Unavailable));
        }

        var scroll = Gtk.ScrolledWindow.New();
        scroll.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        scroll.SetMaxContentHeight(160);
        scroll.SetPropagateNaturalHeight(true);
        scroll.SetHexpand(true);
        scroll.SetChild(lines);
        selectionBar.Append(scroll);
        selectionBar.Append(Ui.TextButton("Done", CloseSelection));
    }
}
