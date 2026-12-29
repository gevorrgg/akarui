using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views;

/// <summary>Profile owns a single scrolling surface. The nested Exercises library is not
/// requested until its row is activated.</summary>
public sealed partial class ProfileView
{
    private Button editProfile = null!;
    private StackPanel dataSection = null!;
    private FrameworkElement calendarSection = null!;
    private ScrollViewer? page;

    private void PresentProfile(StatisticsState statistics)
    {
        Leave();
        var settings = Ui.IconButton(Glyphs.Options, "Settings", (_, _) => Navigator.ShowPageNamed("settings"), 36);
        editProfile = new Button
        {
            Padding = new Thickness(4),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(12),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        editProfile.Click += async (_, _) => await EditProfileAsync();
        RefreshIdentity();
        dataSection = Ui.Column(0);
        RefreshDataSection();
        var exercises = ListRow.Create(Theme, "Exercises", "", ExerciseIcons.Library(Theme), [],
            () => Navigator.ShowPageNamed("exercises"));
        var column = Ui.Column(Theme.Gap * 2, editProfile, CreateSection("Progress", ProgressSections(statistics), Theme),
            dataSection, CreateSection("Exercises", exercises, Theme));
        page = CreatePage(column, 820);
        page.Loaded += (_, _) => RestorePosition();
        Content = PageStack.WithHeader(PageHeader.Create("Profile", Theme, [settings]), page);
    }

    private void RefreshIdentity()
    {
        var identity = App.Identity.Current;
        var avatar = App.Avatar.Create(identity.Name, identity.Picture, 72);
        var name = Ui.Heading(identity.Name, Theme);
        name.VerticalAlignment = VerticalAlignment.Center;
        var row = new Grid { ColumnSpacing = 18 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(name, 1);
        row.Children.Add(avatar);
        row.Children.Add(name);
        editProfile.Content = row;
        ToolTipService.SetToolTip(editProfile, "Edit Profile");
        AutomationProperties.SetName(editProfile, $"Edit Profile · {identity.Name}");
    }

    private void RefreshDataSection()
    {
        dataSection.Children.Clear();
        dataSection.Children.Add(CreateDataSection());
    }

    public override void Leave()
    {
        if (page is { IsLoaded: true }) App.ProfileScrollOffset = page.VerticalOffset;
    }

    private void RestorePosition()
    {
        if (page is not { IsLoaded: true }) return;
        if (App.ShowStudyDays)
        {
            page.UpdateLayout();
            var top = calendarSection.TransformToVisual(page).TransformPoint(default).Y;
            App.ProfileScrollOffset = Math.Max(0, page.VerticalOffset + top - 20);
            App.ShowStudyDays = false;
        }
        ScrollTo(page, App.ProfileScrollOffset);
    }
}
