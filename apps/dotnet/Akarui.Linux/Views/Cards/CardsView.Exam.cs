using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Linux.Controls;

namespace Akarui.Linux.Views;

/// <summary>Exam setup belongs to Cards; the engine counts eligible questions for this specific selection.</summary>
public sealed partial class CardsView
{
    private const string ExamIcon = "document-edit-symbolic";
    private readonly Gtk.Label lastExam = Ui.Muted("", "caption-text");
    private Gtk.Button examButton = null!;

    private Gtk.Button CreateExamButton()
    {
        examButton = Ui.IconButton(ExamIcon, "Start Exam", async () => await OpenExamAsync());
        examButton.SetSensitive(false);

        return examButton;
    }

    /// <summary>The available page width (not the window width) accounts for a visible sidebar.</summary>
    private Gtk.DrawingArea WatchHeaderWidth()
    {
        var sizeWatch = Gtk.DrawingArea.New();
        sizeWatch.SetHexpand(true);
        sizeWatch.SetContentHeight(0);
        var wide = Adw.ButtonContent.New();
        wide.SetIconName(ExamIcon);
        wide.SetLabel("Start Exam");
        var compact = true;
        sizeWatch.OnResize += (_, args) => GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_HIGH_IDLE, () =>
        {
            var narrow = args.Width < 540;

            if (compact != narrow)
            {
                compact = narrow;

                if (compact)
                {
                    examButton.AddCssClass("circular");
                    examButton.SetIconName(ExamIcon);
                }
                else
                {
                    examButton.RemoveCssClass("circular");
                    examButton.SetChild(wide);
                }
            }

            return false;
        });

        return sizeWatch;
    }

    private async Task OpenExamAsync()
    {
        if (!browser.CanStartExam || state is not BrowseState visible)
        {
            return;
        }

        var revision = browser.Revision;
        examButton.SetSensitive(false);
        try
        {
            var category = ExamCategory.From(visible);
            var options = await browser.GetOptionsAsync(category);

            if (revision != browser.Revision)
            {
                return;
            }

            if (!options.Modes.Any(mode => mode.Count > 0))
            {
                Navigator.ShowToast("No exam questions are available for these cards.");
                return;
            }

            var request = await ConfigureExamAsync(category, options);
            if (request is not null && revision == browser.Revision)
            {
                Navigator.StartSession(focus: new SessionFocus(Exam: request));
            }
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("The exam could not be prepared", error);
        }
        finally
        {
            if (revision == browser.Revision)
            {
                examButton.SetSensitive(true);
            }
        }
    }

    private Task<ExamRequest?> ConfigureExamAsync(ExamCategory category, ExamOptions options)
    {
        var modes = options.Modes.Where(mode => mode.Count > 0).ToList();
        var modeLabels = modes.Select(mode => $"{mode.Label} · {mode.Count}").ToArray();
        var selectedMode = Math.Max(0, modes.FindIndex(mode => mode.Value == options.Mode));
        var counts = ExamOptions.Presets.ToList();
        var countLabels = counts.Select(count => count == 0 ? "All" : count.ToString()).Append("Custom").ToArray();
        var initialCount = counts.IndexOf(options.QuestionCount);
        var selectedCount = initialCount >= 0 ? initialCount : counts.Count;
        var finished = new TaskCompletionSource<ExamRequest?>();
        var dialog = Adw.Dialog.New();
        dialog.SetTitle("Start Exam");
        dialog.SetContentWidth(440);
        dialog.SetFollowsContentSize(true);
        var modeMenu = Adw.ComboRow.New();
        modeMenu.SetTitle("Mode");
        modeMenu.SetModel(Gtk.StringList.New(modeLabels));
        modeMenu.SetSelected((uint)selectedMode);
        var countMenu = Adw.ComboRow.New();
        countMenu.SetTitle("Questions");
        countMenu.SetModel(Gtk.StringList.New(countLabels));
        countMenu.SetSelected((uint)selectedCount);
        var custom = Adw.EntryRow.New();
        custom.SetTitle("Custom count");
        custom.SetText(options.QuestionCount > 0 ? options.QuestionCount.ToString() : "");
        var fields = Gtk.ListBox.New();
        fields.AddCssClass("boxed-list");
        fields.SetSelectionMode(Gtk.SelectionMode.None);
        fields.Append(modeMenu);
        fields.Append(countMenu);
        fields.Append(custom);
        var hint = Ui.Muted("");
        ExamRequest? request = null;
        var start = Ui.PrimaryButton("Start Exam", () =>
        {
            finished.TrySetResult(request);
            dialog.Close();
        });
        var cancel = Ui.QuietButton("Cancel", () => dialog.Close());

        void Refresh()
        {
            selectedMode = (int)modeMenu.GetSelected();
            selectedCount = (int)countMenu.GetSelected();
            custom.SetVisible(selectedCount == counts.Count);
            var mode = modes[selectedMode];
            var number = selectedCount < counts.Count ? counts[selectedCount] :
                int.TryParse(custom.GetText(), out var typed) && typed > 0 ? typed : -1;
            request = options.Prepare(category, mode.Value, number);
            start.SetSensitive(request is not null);
            hint.SetText(request is null ? $"Choose 1–{ExamOptions.MaximumQuestions:N0} questions or All." : "Exam results do not change your study progress.");
        }

        modeMenu.OnNotify += (_, args) => { if (args.Pspec.GetName() == "selected") Refresh(); };
        countMenu.OnNotify += (_, args) => { if (args.Pspec.GetName() == "selected") Refresh(); };
        custom.OnChanged += (_, _) => Refresh();
        Refresh();
        var column = Ui.Column(14, Ui.Heading(options.Category), fields, hint, Ui.Row(8, cancel, start));
        column.SetMarginTop(12);
        column.SetMarginBottom(20);
        column.SetMarginStart(20);
        column.SetMarginEnd(20);
        dialog.SetChild(column);
        dialog.SetDefaultWidget(start);
        dialog.OnClosed += (_, _) => finished.TrySetResult(null);
        dialog.Present(Navigator.Window);

        return finished.Task;
    }
}
