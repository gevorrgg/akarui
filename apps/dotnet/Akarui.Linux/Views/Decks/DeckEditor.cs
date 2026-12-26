using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// The name, description and symbols of a lesson. The engine reads the pasted text for its script.
/// </summary>
public static class DeckEditor
{
    public static Task<DeckDetail?> EditAsync(
        Gtk.Window parent,
        Theme theme,
        string heading,
        DeckEditorFields editor,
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

        var text = Gtk.TextView.New();
        var buffer = text.GetBuffer();
        buffer.SetText(symbols, -1);
        var entry = CreateSymbolEntry(text, editor.Placeholder);
        var title = Ui.Text(editor.Label, "heading");
        var note = Ui.Muted(editor.Hint, "caption-text");

        var column = Ui.Column(12, fields, title, entry, note);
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

    /// <summary>A multiline field whose placeholder is never part of the text sent to the engine.</summary>
    private static Gtk.Frame CreateSymbolEntry(Gtk.TextView text, string placeholder)
    {
        text.SetWrapMode(Gtk.WrapMode.WordChar);
        text.AddCssClass("japanese");
        text.SetTopMargin(10);
        text.SetBottomMargin(10);
        text.SetLeftMargin(12);
        text.SetRightMargin(12);
        text.SetTooltipText(placeholder);

        var scroll = Gtk.ScrolledWindow.New();
        scroll.SetMinContentHeight(110);
        scroll.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        scroll.SetChild(text);

        var prompt = Ui.Muted(placeholder);
        prompt.SetMarginTop(12);
        prompt.SetMarginStart(12);
        prompt.SetValign(Gtk.Align.Start);
        prompt.SetCanTarget(false);
        var buffer = text.GetBuffer();
        prompt.SetVisible(buffer.GetCharCount() == 0);
        buffer.OnChanged += (_, _) => prompt.SetVisible(buffer.GetCharCount() == 0);

        var overlay = Gtk.Overlay.New();
        overlay.SetChild(scroll);
        overlay.AddOverlay(prompt);
        var frame = Gtk.Frame.New(null);
        frame.AddCssClass("card");
        frame.SetChild(overlay);

        return frame;
    }
}
