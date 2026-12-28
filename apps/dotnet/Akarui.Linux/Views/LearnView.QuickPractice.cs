using Akarui.Linux.Controls;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>Learn and its dialog render the same four slots. Only the dashboard starts a session.</summary>
public sealed partial class LearnView
{
    private bool isEditingPins;
    private bool AnimatePins => Theme.UsesAnimations && Gtk.Settings.GetDefault()?.GtkEnableAnimations != false;

    private Gtk.Box CreateQuickPractice(HomeState home)
    {
        var heading = Ui.Heading("Quick Practice");
        heading.SetHexpand(true);
        var library = home.QuickPracticeLibrary;
        var tiles = Gtk.Stack.New();
        tiles.AddChild(PracticeGrid(library?.Pinned ?? home.QuickPractice ?? []));
        var edit = Ui.TextButton("Edit", () =>
        {
            if (library is null || isEditingPins) return;
            EditPins(library, saved =>
            {
                library = saved;
                Motion.CrossfadeTo(tiles, PracticeGrid(saved.Pinned), AnimatePins);
            });
        });
        edit.SetSensitive(library is not null);

        return Ui.Column(8, Ui.Row(8, heading, edit), tiles);
    }

    private Gtk.Grid PracticeGrid(IReadOnlyList<Practice> pins, Action<Gtk.Button, int>? configure = null)
    {
        var grid = Gtk.Grid.New();
        grid.SetColumnHomogeneous(true);
        grid.SetRowHomogeneous(true);
        grid.SetColumnSpacing(8);
        grid.SetRowSpacing(8);

        for (var index = 0; index < pins.Count; index++)
        {
            var practice = pins[index];
            var title = Ui.Text(practice.Name);
            title.SetHexpand(true);
            var label = Ui.Row(10, ExerciseIcons.Category(practice.IconCategory), title);
            var tile = Gtk.Button.New();
            tile.AddCssClass("practice-pin");
            tile.SetSizeRequest(-1, 64);
            tile.SetChild(label);
            if (configure is null)
            {
                tile.SetSensitive(practice.Available);
                tile.SetTooltipText(practice.Available ? practice.Name : "Not currently available");
                tile.OnClicked += (_, _) => Navigator.StartSession(focus: new SessionFocus(QuickId: practice.Id));
            }
            else
            {
                label.Append(Gtk.Image.NewFromIconName("go-down-symbolic"));
                configure(tile, index);
            }
            grid.Attach(tile, index % 2, index / 2, 1, 1);
        }

        return grid;
    }

    /// <summary>Open synchronously with the engine's menu from home, not a second engine round trip.</summary>
    private void EditPins(PracticeLibrary library, Action<PracticeLibrary> apply)
    {
        isEditingPins = true;
        var dialog = Adw.Dialog.New();
        var draft = new PracticePins(library);
        var error = Ui.Text("", "error");
        error.SetVisible(false);
        var gridHost = Gtk.Stack.New();
        var cancel = Ui.QuietButton("Cancel", () => dialog.Close());
        var done = Ui.PrimaryButton("Done", async () =>
        {
            dialog.SetCanClose(false);
            dialog.SetSensitive(false);
            try
            {
                var saved = await App.Engine.SendAsync<PracticeLibrary>("quick.save", new { ids = draft.Ids });
                apply(saved);
                dialog.ForceClose();
            }
            catch (Exception failure)
            {
                dialog.SetSensitive(true);
                dialog.SetCanClose(true);
                error.SetText(failure.Message);
                error.SetVisible(true);
            }
        });
        var restore = Gtk.Button.NewWithLabel("Restore Defaults");
        restore.AddCssClass("flat");
        restore.OnClicked += (_, _) =>
        {
            draft.RestoreDefaults();
            Refresh();
        };
        restore.SetHalign(Gtk.Align.Start);
        restore.SetHexpand(true);

        void Refresh(int? focusPosition = null)
        {
            restore.SetSensitive(!draft.IsDefault);
            var tiles = new List<Gtk.Button>();
            var grid = PracticeGrid(draft.Pinned, (tile, index) =>
            {
                tiles.Add(tile);
                tile.SetTooltipText($"Replace or move {draft.Pinned[index].Name} (Ctrl+arrows to move)");
                tile.OnClicked += (_, _) => OpenPinMenu(tile, draft, index, () => Refresh(index));
                AttachReordering(tile, tiles, draft, index, position => Refresh(position));
            });
            Motion.CrossfadeTo(gridHost, grid, AnimatePins);
            if (focusPosition is int focusIndex) tiles[focusIndex].GrabFocus();
        }

        Refresh();
        var column = Ui.Column(12,
            Ui.Centered(Ui.Heading("Quick Practice")),
            Ui.Centered(Ui.Muted("Choose an exercise or drag to reorder.")),
            gridHost, error, Ui.Row(8, restore, cancel, done));
        column.SetMarginStart(20);
        column.SetMarginEnd(20);
        column.SetMarginTop(14);
        column.SetMarginBottom(18);
        var scroll = Gtk.ScrolledWindow.New();
        scroll.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        scroll.SetPropagateNaturalHeight(true);
        scroll.SetChild(column);
        dialog.SetContentWidth(520);
        dialog.SetFollowsContentSize(true);
        dialog.SetTitle("Quick Practice");
        dialog.SetChild(scroll);
        dialog.OnClosed += (_, _) => isEditingPins = false;
        dialog.Present(Navigator.Window);
    }

    /// <summary>The tile owns a native GTK dropdown, including check marks, key navigation and dismissal.</summary>
    private static void OpenPinMenu(Gtk.Button tile, PracticePins draft, int index, Action refresh)
    {
        var model = Gio.Menu.New();
        var actions = Gio.SimpleActionGroup.New();
        var current = draft.Pinned[index];
        var option = 0;
        foreach (var choice in draft.ChoicesFor(index))
        {
            var name = $"choose-{option++}";
            var action = Gio.SimpleAction.NewStateful(name, null, GLib.Variant.NewBoolean(choice.Id == current.Id));
            action.OnActivate += (_, _) =>
            {
                if (choice.Id == current.Id) return;
                draft.Replace(index, choice);
                refresh();
            };
            actions.AddAction(action);
            model.Append(choice.Name, $"practice.{name}");
        }
        var menu = Gtk.PopoverMenu.NewFromModel(model);
        menu.InsertActionGroup("practice", actions);
        menu.SetPosition(Gtk.PositionType.Bottom);
        menu.SetHasArrow(false);
        menu.SetParent(tile);
        tile.AddCssClass("choosing");
        menu.OnClosed += (_, _) =>
        {
            tile.RemoveCssClass("choosing");
            GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () =>
            {
                menu.Unparent();
                return false;
            });
        };
        menu.Popup();
    }

    /// <summary>Claim only a real drag, leaving ordinary click and keyboard activation to GTK.</summary>
    private static void AttachReordering(Gtk.Button tile, List<Gtk.Button> tiles, PracticePins draft, int index, Action<int> refresh)
    {
        var keys = Gtk.EventControllerKey.New();
        keys.OnKeyPressed += (_, args) =>
        {
            if ((args.State & Gdk.ModifierType.ControlMask) == 0) return false;
            var destination = index;
            if (args.Keyval == Gdk.Constants.KEY_Left && index % 2 == 1) destination--;
            if (args.Keyval == Gdk.Constants.KEY_Right && index % 2 == 0) destination++;
            if (args.Keyval == Gdk.Constants.KEY_Up && index >= 2) destination -= 2;
            if (args.Keyval == Gdk.Constants.KEY_Down && index < 2) destination += 2;
            if (destination == index) return false;
            draft.Move(draft.Pinned[index].Id, destination);
            refresh(destination);
            return true;
        };
        tile.AddController(keys);

        var drag = Gtk.GestureDrag.New();
        drag.SetPropagationPhase(Gtk.PropagationPhase.Capture);
        var target = index;
        drag.OnDragUpdate += (gesture, args) =>
        {
            if (Math.Abs(args.OffsetX) + Math.Abs(args.OffsetY) < 8) return;
            gesture.SetState(Gtk.EventSequenceState.Claimed);
            var column = Math.Clamp(index % 2 + (int)Math.Round(args.OffsetX / (tile.GetWidth() + 8)), 0, 1);
            var row = Math.Clamp(index / 2 + (int)Math.Round(args.OffsetY / (tile.GetHeight() + 8)), 0, 1);
            tiles[target].RemoveCssClass("suggested-action");
            target = row * 2 + column;
            tiles[target].AddCssClass("suggested-action");
        };
        drag.OnDragEnd += (_, _) =>
        {
            tiles[target].RemoveCssClass("suggested-action");
            if (target == index) return;
            draft.Move(draft.Pinned[index].Id, target);
            refresh(target);
            target = index;
        };
        drag.OnCancel += (_, _) =>
        {
            tiles[target].RemoveCssClass("suggested-action");
            target = index;
        };
        tile.AddController(drag);
    }
}
