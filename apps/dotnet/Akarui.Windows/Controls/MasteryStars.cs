using Akarui.Shared.Protocol;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace Akarui.Windows.Controls;

/// <summary>The stars of a character: one for each thing the learner can do with it, the others faint.</summary>
public static class MasteryStars
{
    public static TextBlock Create(int starCount, int mostStars, Theme theme, double size)
    {
        var stars = new TextBlock { FontSize = size, HorizontalAlignment = HorizontalAlignment.Center };
        stars.Inlines.Add(new Run { Text = new string('★', starCount), Foreground = theme.AccentBrush });
        stars.Inlines.Add(new Run { Text = new string('★', mostStars - starCount), Foreground = theme.GhostBrush });
        AutomationProperties.SetName(stars, MasteryWording.Stars(starCount, mostStars));

        return stars;
    }

    /// <summary>The stars, and what is known and comes next.</summary>
    public static StackPanel CreateWithDescription(Mastery mastery, Theme theme)
    {
        return Ui.Column(2, Create(mastery.StarCount, mastery.MostStars, theme, Ui.TitleSize), Ui.Centered(Ui.Muted(mastery.Description, theme, Ui.CaptionSize)));
    }
}
