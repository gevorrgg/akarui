using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// The name, description and kanji of a deck of the learner's own, in a dialog. Kanji are typed or
/// pasted; the engine keeps each known kanji once and drops anything else.
/// </summary>
public static class DeckEditor
{
    public static Task<DeckDetail?> EditAsync(
        Gtk.Window parent,
        Theme theme,
        string heading,
        string name,
        string description,
        string symbols,
        Func<string, string, string, Task<DeckDetail>> save)
    {
        var finished = new TaskCompletionSource<DeckDetail?>();
        var dialog = Adw.Dialog.New();
        dialog.SetTitle(heading);
        dialog.SetContentWidth(520);

        var nameRow = Adw.EntryRow.New();
        nameRow.SetTitle("Name");
        nameRow.SetText(name);

        var descriptionRow = Adw.EntryRow.New();
        descriptionRow.SetTitle("Description (optional)");
        descriptionRow.SetText(description);

        var fields = Gtk.ListBox.New();
        fields.AddCssClass("boxed-list");
        fields.SetSelectionMode(Gtk.SelectionMode.None);
        fields.Append(nameRow);
        fields.Append(descriptionRow);

        var kanjiText = Gtk.TextView.New();
        kanjiText.GetBuffer().SetText(symbols, -1);
        kanjiText.SetWrapMode(Gtk.WrapMode.Char);
        kanjiText.AddCssClass("japanese");
        kanjiText.AddCssClass("kanji-entry");
        kanjiText.SetTopMargin(10);
        kanjiText.SetBottomMargin(10);
        kanjiText.SetLeftMargin(12);
        kanjiText.SetRightMargin(12);
        kanjiText.SetSizeRequest(-1, 110);

        var kanjiFrame = Gtk.Frame.New(null);
        kanjiFrame.AddCssClass("card");
        kanjiFrame.SetChild(kanjiText);

        var kanjiTitle = Ui.Text("Kanji", "heading");
        var note = Ui.Muted("Type or paste kanji. Only kanji are kept, each once. Progress with them is shared with every other lesson.", "caption-text");

        var column = Ui.Column(12, fields, kanjiTitle, kanjiFrame, note);
        column.SetMarginTop(12);
        column.SetMarginBottom(24);
        column.SetMarginStart(24);
        column.SetMarginEnd(24);

        var cancel = Gtk.Button.NewWithLabel("Cancel");
        cancel.OnClicked += (_, _) => dialog.Close();

        var saveButton = Gtk.Button.NewWithLabel("Save");
        saveButton.AddCssClass("suggested-action");
        saveButton.SetSensitive(name.Trim().Length > 0);
        nameRow.OnChanged += (_, _) => saveButton.SetSensitive(nameRow.GetText().Trim().Length > 0);

        var error = Ui.Text("", "error");
        error.SetVisible(false);
        column.Append(error);

        saveButton.OnClicked += async (_, _) =>
        {
            saveButton.SetSensitive(false);
            var buffer = kanjiText.GetBuffer();
            buffer.GetBounds(out var start, out var end);
            var typed = buffer.GetText(start, end, false);

            try
            {
                var saved = await save(nameRow.GetText().Trim(), descriptionRow.GetText().Trim(), typed);
                finished.TrySetResult(saved);
                dialog.Close();
            }
            catch (Exception failure)
            {
                error.SetText(failure.Message);
                error.SetVisible(true);
                saveButton.SetSensitive(true);
            }
        };

        var header = Adw.HeaderBar.New();
        header.SetShowStartTitleButtons(false);
        header.SetShowEndTitleButtons(false);
        header.PackStart(cancel);
        header.PackEnd(saveButton);

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(column);
        dialog.SetChild(toolbar);
        dialog.SetDefaultWidget(saveButton);
        dialog.OnClosed += (_, _) => finished.TrySetResult(null);
        dialog.Present(parent);

        return finished.Task;
    }
}
