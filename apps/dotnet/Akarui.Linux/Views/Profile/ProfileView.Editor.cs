using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;

namespace Akarui.Linux.Views;

/// <summary>A transient editor. All actions except Save change only its draft.</summary>
public sealed partial class ProfileView
{
    private void EditProfile()
    {
        var draft = new ProfileDraft(App.Identity.Current);
        var avatar = new AvatarImage();
        var dialog = Adw.Dialog.New();
        dialog.SetTitle("Edit Profile");
        dialog.SetContentWidth(400);
        dialog.SetFollowsContentSize(true);
        var cancel = Ui.QuietButton("Cancel", () => dialog.Close());
        var save = Gtk.Button.NewWithLabel("Save");
        save.AddCssClass("suggested-action");
        var picture = Ui.Column(0);
        picture.SetHalign(Gtk.Align.Center);
        var remove = Gtk.Button.NewWithLabel("Remove Photo");
        var choose = Gtk.Button.NewWithLabel("Change Photo");
        remove.AddCssClass("flat");
        choose.AddCssClass("flat");
        choose.AddCssClass("accent-text");
        var actions = Ui.Row(8, choose, remove);
        actions.SetHalign(Gtk.Align.Center);
        var name = Gtk.Entry.New();
        name.SetHexpand(true);
        name.SetText(draft.Name);
        name.SetMaxLength(80);
        name.SetActivatesDefault(true);
        name.SetTooltipText("Name");
        name.OnChanged += (_, _) =>
        {
            draft.Name = name.GetText();
            save.SetSensitive(draft.CanSave);
        };
        var roll = Gtk.Button.NewFromIconName("akarui-dice-symbolic");
        roll.SetTooltipText("Suggest another name");
        roll.AddCssClass("flat");
        var error = Ui.Text("", "error");
        error.SetVisible(false);
        var column = Ui.Column(10, picture, actions, Ui.Text("Name", "heading"), Ui.Row(8, name, roll), error);
        column.SetMarginStart(24);
        column.SetMarginEnd(24);
        column.SetMarginTop(12);
        column.SetMarginBottom(24);

        void UpdatePreview()
        {
            Ui.RemoveAllChildren(picture);
            picture.Append(avatar.Create(draft.Name, draft.Photo ?? draft.Illustration, 80));
            remove.SetVisible(draft.Photo is not null);
        }

        async Task ChooseAsync()
        {
            if (await AvatarImage.ChoosePhotoAsync(Navigator.Window) is { } photo) draft.Photo = photo;
        }

        async Task SuggestAsync()
        {
            await App.Identity.SuggestAsync(draft);
            name.SetText(draft.Name);
        }

        async Task RunAsync(Func<Task> action)
        {
            error.SetVisible(false);
            // Leave keyboard focus inside the dialog while its input controls are unavailable.
            cancel.GrabFocus();
            column.SetSensitive(false);
            save.SetSensitive(false);
            try
            {
                await action();
                UpdatePreview();
            }
            catch (Exception failure)
            {
                error.SetText(failure.Message);
                error.SetVisible(true);
            }
            finally
            {
                column.SetSensitive(true);
                save.SetSensitive(draft.CanSave);
            }
        }

        async Task SaveAsync()
        {
            if (!draft.CanSave || !save.GetSensitive()) return;
            save.GrabFocus();
            dialog.SetCanClose(false);
            dialog.SetSensitive(false);
            try
            {
                await App.Identity.SaveAsync(draft);
                RefreshIdentity();
                dialog.ForceClose();
            }
            catch (Exception failure)
            {
                dialog.SetSensitive(true);
                dialog.SetCanClose(true);
                error.SetText(failure.Message);
                error.SetVisible(true);
            }
        }

        remove.OnClicked += (_, _) =>
        {
            draft.Photo = null;
            UpdatePreview();
        };
        choose.OnClicked += async (_, _) => await RunAsync(ChooseAsync);
        roll.OnClicked += async (_, _) => await RunAsync(SuggestAsync);
        save.OnClicked += async (_, _) => await SaveAsync();

        var header = Adw.HeaderBar.New();
        header.SetShowStartTitleButtons(false);
        header.SetShowEndTitleButtons(false);
        header.PackStart(cancel);
        header.PackEnd(save);
        UpdatePreview();
        dialog.SetChild(WithHeader(header, column));
        dialog.SetDefaultWidget(save);
        var keys = Gtk.EventControllerKey.New();
        keys.SetPropagationPhase(Gtk.PropagationPhase.Capture);
        keys.OnKeyPressed += (_, args) =>
        {
            if (args.Keyval != Gdk.Constants.KEY_Escape || !dialog.GetCanClose()) return false;
            return dialog.Close();
        };
        dialog.AddController(keys);
        dialog.Present(Navigator.Window);
    }
}
