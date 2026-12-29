using Akarui.Linux.Controls;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>Profile owns a single scrolling surface. The nested Exercises library is not
/// requested until its row is activated.</summary>
public sealed partial class ProfileView
{
    private Gtk.Button editProfile = null!;
    private Gtk.Box dataSection = null!;
    private Gtk.Widget calendarSection = null!;
    private Gtk.ScrolledWindow? page;

    protected override IEnumerable<Gtk.Widget> HeaderActions() =>
        [Ui.IconButton(Ui.Icons.Settings, "Settings", () => Navigator.ShowPageNamed("settings"))];

    private void PresentProfile(StatisticsState statistics)
    {
        Leave();
        editProfile = Gtk.Button.New();
        editProfile.AddCssClass("flat");
        // Align the text, not the button: a start-aligned button can be measured at the
        // wrapping label's minimum width even when the whole column is available.
        editProfile.SetHalign(Gtk.Align.Fill);
        editProfile.OnClicked += (_, _) => EditProfile();
        RefreshIdentity();
        dataSection = Ui.Column(0);
        RefreshDataSection();
        var column = Ui.Column(Theme.Gap * 2, editProfile, CreateSection("Progress", ProgressSections(statistics)),
            dataSection, CreateSection("Exercises", OpenExercisesRow()));

        page = Ui.Page(column, 820);
        SetContent(page);
        var adjustment = page.GetVadjustment()!;
        var waitingForLayout = true;
        adjustment.OnChanged += (_, _) =>
        {
            if (!waitingForLayout || adjustment.GetPageSize() <= 0) return;
            waitingForLayout = false;
            RestorePosition();
        };
    }

    private void RefreshIdentity()
    {
        var identity = App.Identity.Current;
        var avatar = App.Avatar.Create(identity.Name, identity.Picture, 72);
        var name = Ui.Text(identity.Name, "title-text", "heading");
        name.SetHexpand(true);
        name.SetValign(Gtk.Align.Center);
        editProfile.SetTooltipText($"Edit Profile · {identity.Name}");
        editProfile.SetChild(Ui.Row(18, avatar, name));
    }

    private void RefreshDataSection()
    {
        Ui.RemoveAllChildren(dataSection);
        dataSection.Append(CreateDataSection());
    }

    private Gtk.Widget OpenExercisesRow()
    {
        var row = new LinkRow("Exercises", "", "", () => Navigator.ShowPageNamed("exercises"));
        row.Row.AddPrefix(ExerciseIcons.Library());
        var list = Gtk.ListBox.New();
        list.AddCssClass("exercise-list");
        list.SetSelectionMode(Gtk.SelectionMode.None);
        list.Append(row.Row);
        return list;
    }

    public override void Leave()
    {
        if (page?.GetVadjustment() is { } rolling && rolling.GetPageSize() > 0)
            App.ProfileScrollOffset = rolling.GetValue();
    }

    /// <summary>Wait for actual allocation before computing the calendar position. A normal
    /// return uses the stored offset and never repeats the explicit jump from Learn.</summary>
    private void RestorePosition()
    {
        var target = page!;
        GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_HIGH_IDLE, () =>
        {
            if (target != page) return false;
            var scroll = target.GetVadjustment()!;
            if (App.ShowStudyDays && calendarSection.TranslateCoordinates(target, 0, 0, out _, out var top))
            {
                App.ShowStudyDays = false;
                App.ProfileScrollOffset = Math.Max(0, scroll.GetValue() + top - 20);
            }

            scroll.SetValue(App.ProfileScrollOffset);
            return false;
        });
    }
}
