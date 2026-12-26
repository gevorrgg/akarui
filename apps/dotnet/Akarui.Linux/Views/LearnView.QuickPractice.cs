using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Linux.Controls;

namespace Akarui.Linux.Views;

/// <summary>Practice launches immediately. Editing changes shortcuts, never ratings or the study route.</summary>
public sealed partial class LearnView
{
    private bool isEditingPins;
    private bool isSavingPins;

    private Gtk.Box CreateQuickPractice(HomeState home)
    {
        var heading = Ui.Heading("Quick Practice");
        heading.SetHexpand(true);
        var edit = Ui.TextButton("Edit", async () => await EditPinsAsync());
        var tiles = Gtk.Grid.New();
        tiles.SetColumnHomogeneous(true);
        tiles.SetRowHomogeneous(true);
        tiles.SetColumnSpacing(8);
        tiles.SetRowSpacing(8);
        var index = 0;

        foreach (var practice in home.QuickPractice ?? [])
        {
            var icon = ExerciseIcons.Category(practice.IconCategory);
            var title = Ui.Text(practice.Name);
            title.SetHexpand(true);
            var tile = Gtk.Button.New();
            tile.SetSizeRequest(-1, 64);
            tile.SetChild(Ui.Row(10, icon, title));
            tile.SetSensitive(practice.Available);
            tile.SetTooltipText(practice.Available ? practice.Name : "Not currently available");
            tile.OnClicked += (_, _) => Navigator.StartSession(focus: new SessionFocus(QuickId: practice.Id));
            tiles.Attach(tile, index % 2, index / 2, 1, 1);
            index++;
        }

        return Ui.Column(8, Ui.Row(8, heading, edit), tiles);
    }

    private async Task EditPinsAsync()
    {
        var library = await App.Engine.SendAsync<PracticeLibrary>("quick.list");
        var draft = new PracticePins(library);
        isEditingPins = true;
        var slots = Ui.Column(6);
        var done = Ui.PrimaryButton("Done", async () => await SavePinsAsync(draft));
        var cancel = Ui.QuietButton("Cancel", async () => await LoadAsync());
        var restore = Ui.TextButton("Restore Defaults", () =>
        {
            draft.RestoreDefaults();
            ShowSlots();
        });

        void ShowSlots()
        {
            Ui.RemoveAllChildren(slots);
            slots.Append(Ui.Muted("Choose a shortcut to replace it. Drag or use the arrows to reorder."));

            for (var index = 0; index < draft.Pinned.Count; index++)
            {
                slots.Append(CreatePinRow(draft, index, ShowChoices, ShowSlots));
            }
        }

        void ShowChoices(int index)
        {
            Ui.RemoveAllChildren(slots);
            slots.Append(Ui.Row(12, Ui.TextButton("Back", ShowSlots), Ui.Heading($"Replace {draft.Pinned[index].Name}")));

            foreach (var choice in draft.Available)
            {
                slots.Append(PracticeChoice(choice.Name, () =>
                {
                    draft.Replace(index, choice);
                    ShowSlots();
                }));
            }
        }

        ShowSlots();
        var page = Ui.Column(14, Ui.Heading("Edit Quick Practice"), Ui.Row(8, done, cancel, restore), slots);
        SetContent(Ui.Page(page, 640));
    }

    private static Gtk.Button PracticeChoice(string title, Action choose)
    {
        var button = Gtk.Button.New();
        button.SetChild(Ui.Text(title));
        button.SetHexpand(true);
        button.OnClicked += (_, _) => choose();

        return button;
    }

    private Gtk.Widget CreatePinRow(PracticePins draft, int index, Action<int> showChoices, Action refresh)
    {
        var pin = draft.Pinned[index];

        void Move(int destination)
        {
            draft.Move(pin.Id, destination);
            refresh();
        }

        var title = pin.Available ? pin.Name : $"{pin.Name} · Unavailable";
        var up = Ui.QuietButton("↑", () => Move(index - 1));
        var down = Ui.QuietButton("↓", () => Move(index + 1));
        var replace = PracticeChoice(title, () => showChoices(index));
        up.SetSensitive(index > 0);
        down.SetSensitive(index + 1 < draft.Pinned.Count);
        up.SetTooltipText($"Move {pin.Name} up");
        down.SetTooltipText($"Move {pin.Name} down");

        var grip = Ui.Text("☰");
        grip.SetMarginStart(6);
        grip.SetMarginEnd(6);
        grip.SetTooltipText($"Drag to reorder {pin.Name}");
        grip.SetCursorFromName("grab");
        var row = Ui.Row(6, grip, replace, up, down);
        var drag = Gtk.GestureDrag.New();
        drag.OnDragBegin += (gesture, _) =>
        {
            gesture.SetState(Gtk.EventSequenceState.Claimed);
            row.AddCssClass("accent-text");
        };
        drag.OnDragEnd += (_, args) =>
        {
            row.RemoveCssClass("accent-text");
            var rowsMoved = (int)Math.Round(args.OffsetY / (row.GetHeight() + 6));
            Move(Math.Clamp(index + rowsMoved, 0, draft.Pinned.Count - 1));
        };
        drag.OnCancel += (_, _) => row.RemoveCssClass("accent-text");
        grip.AddController(drag);

        return row;
    }

    private async Task SavePinsAsync(PracticePins draft)
    {
        if (isSavingPins)
        {
            return;
        }

        isSavingPins = true;
        try
        {
            await App.Engine.SendAsync("quick.save", new { ids = draft.Ids });
            await LoadAsync();
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("Could not save shortcuts", error);
        }
        finally
        {
            isSavingPins = false;
        }
    }
}
