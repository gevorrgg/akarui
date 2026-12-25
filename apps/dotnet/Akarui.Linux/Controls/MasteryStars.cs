using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Controls;

/// <summary>The stars of a character: one for each thing the learner can do with it, the others faint.</summary>
public static class MasteryStars
{
    public static Gtk.Box Create(int starCount, int mostStars, string sizeClass)
    {
        var reached = Ui.Text(new string('★', starCount), sizeClass, "accent-text");
        var missing = Ui.Text(new string('★', mostStars - starCount), sizeClass, "ghost-text");
        var stars = Ui.Row(0, reached, missing);
        stars.SetHalign(Gtk.Align.Center);
        stars.SetTooltipText(MasteryWording.Stars(starCount, mostStars));

        return stars;
    }

    /// <summary>The stars, and what is known and comes next.</summary>
    public static Gtk.Box CreateWithDescription(Mastery mastery)
    {
        return Ui.Column(2, Create(mastery.StarCount, mastery.MostStars, "title-text"), Ui.Centered(Ui.Muted(mastery.Description, "caption-text")));
    }
}
