using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace Akarui.Windows.Controls;

/// <summary>Native toggle states and generic tooltips never disclose a question's answer.</summary>
internal static class MarkButtons
{
    public static StackPanel Create(MarkState mark, AppState app, INavigator navigator, Action? settled = null) =>
        Create(new MarkEditor(app.Engine, mark), app, navigator, settled);

    public static StackPanel Create(MarkEditor editor, AppState app, INavigator navigator, Action? settled = null)
    {
        var flag = Button("Mark as difficult", Flag(), editor.ToggleDifficultAsync);
        var bookmark = Button("Save", Bookmark(), editor.ToggleSavedAsync);
        var orange = new SolidColorBrush(Theme.ParseColor(app.Theme.IsDark ? "#FFAC55" : "#AF4A00"));
        var blue = new SolidColorBrush(Theme.ParseColor(app.Theme.IsDark ? "#80BAFF" : "#165FCA"));
        void Show(MarkState current)
        {
            ShowIcon(flag, current.Difficult, orange, app.Theme);
            ShowIcon(bookmark, current.Saved, blue, app.Theme);
        }

        Show(editor.Displayed);
        editor.Changed += Show;
        editor.WriteFailed += () => navigator.ShowToast("Could not save this change. Please try again.");
        editor.Settled += settled;
        var pair = Ui.Row(2, flag, bookmark);
        pair.VerticalAlignment = VerticalAlignment.Center;
        return pair;
    }

    private static ToggleButton Button(string label, Polygon icon, Func<Task> toggle)
    {
        var button = new ToggleButton
        {
            Content = icon, Width = 38, Height = 38, MinWidth = 0,
            AllowFocusOnInteraction = false, CornerRadius = new CornerRadius(19),
            Padding = new Thickness(0), BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        AutomationProperties.SetName(button, label);
        ToolTipService.SetToolTip(button, label);
        button.Click += async (_, _) => await toggle();
        return button;
    }

    private static void ShowIcon(ToggleButton button, bool active, SolidColorBrush color, Theme theme)
    {
        button.IsChecked = active;
        var icon = (Polygon)button.Content;
        icon.Stroke = active ? color : theme.InkBrush;
        icon.Fill = active ? color : null;
        // Preserve the icon's semantic colour instead of applying the system accent twice.
        button.Resources["ToggleButtonBackgroundChecked"] = theme.SurfaceBrush;
        button.Resources["ToggleButtonBackgroundCheckedPointerOver"] = theme.AccentSoftBrush;
        button.Resources["ToggleButtonBackgroundCheckedPressed"] = theme.GhostBrush;
    }

    private static Polygon Flag() => Icon(
        new(3, 18), new(3, 2), new(10, 2), new(11, 4), new(17, 4),
        new(17, 13), new(10, 13), new(9, 11), new(3, 11));

    private static Polygon Bookmark() => Icon(
        new(4, 2), new(16, 2), new(16, 18), new(10, 14), new(4, 18));

    private static Polygon Icon(params Point[] vertices)
    {
        var points = new PointCollection();
        foreach (var vertex in vertices)
        {
            points.Add(vertex);
        }

        return new Polygon
        {
            Width = 20, Height = 20, Points = points,
            StrokeThickness = 1.7, StrokeLineJoin = PenLineJoin.Round,
        };
    }
}
