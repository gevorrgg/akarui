using Akarui.Windows.Services;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Akarui.Windows.Controls;

/// <summary>
/// The search field of every page: a magnifier and the text, which its cross or Escape clears. As tall
/// and as round as a SegmentedChoice, so that the two sit well side by side.
/// </summary>
public sealed class SearchField : UserControl
{
    private const double FieldHeight = 38;

    private readonly Theme theme;
    private string fullPlaceholder;
    private readonly TextBox textBox;
    private readonly FontIcon magnifier = Ui.Icon(Glyphs.Search, 15);
    /// <summary>Drawn over the field, so that a thicker line on focus moves nothing.</summary>
    private readonly Border outline = new() { CornerRadius = new CornerRadius(Theme.ControlRadius + 3), IsHitTestVisible = false };

    public SearchField(string name, string placeholder, Theme theme)
    {
        this.theme = theme;
        fullPlaceholder = placeholder;
        textBox = CreateTextBox(name, placeholder);
        Content = CreateLayout();
        IsTabStop = false;
        SizeChanged += (_, _) => ShowPlaceholder();
        ShowFocus(isFocused: false);
    }

    public string Text
    {
        get => textBox.Text;
        set => textBox.Text = value;
    }

    /// <summary>Change what is being searched without replacing the field or moving the header.</summary>
    public void Reset(string placeholder)
    {
        fullPlaceholder = placeholder;
        ShowPlaceholder();
        textBox.Text = "";
    }

    public event Action<string>? Changed;

    internal event Action? Opened;

    public void FocusText()
    {
        if (Visibility == Visibility.Collapsed)
        {
            Visibility = Visibility.Visible;
            Opened?.Invoke();
        }
        textBox.Focus(FocusState.Keyboard);
    }

    private void ShowPlaceholder() => textBox.PlaceholderText = ActualWidth < 280 ? "Search" : fullPlaceholder;

    private Grid CreateLayout()
    {
        var layout = new Grid
        {
            Height = FieldHeight,
            Background = theme.SurfaceBrush,
            CornerRadius = outline.CornerRadius,
        };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        magnifier.Margin = new Thickness(14, 0, 10, 0);
        textBox.Margin = new Thickness(0, 0, 8, 0);
        Grid.SetColumn(textBox, 1);
        Grid.SetColumnSpan(outline, 2);

        layout.Children.Add(magnifier);
        layout.Children.Add(textBox);
        layout.Children.Add(outline);
        // The magnifier and the edges belong to the field too.
        layout.Tapped += (_, _) => textBox.Focus(FocusState.Pointer);

        return layout;
    }

    private TextBox CreateTextBox(string name, string placeholder)
    {
        var box = new TextBox
        {
            PlaceholderText = placeholder,
            FontSize = Ui.BodySize,
            FontFamily = Theme.InterfaceFont,
            Padding = new Thickness(0),
            MinHeight = 0,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };

        RemoveFrame(box.Resources);
        AutomationProperties.SetName(box, name);
        box.GotFocus += (_, _) => ShowFocus(isFocused: true);
        box.LostFocus += (_, _) => ShowFocus(isFocused: false);
        box.TextChanged += (_, _) => Changed?.Invoke(box.Text);
        box.KeyDown += (_, args) =>
        {
            var clearsText = args.Key == VirtualKey.Escape && box.Text.Length > 0;

            if (clearsText)
            {
                box.Text = "";
                args.Handled = true;
            }
        };

        return box;
    }

    private void ShowFocus(bool isFocused)
    {
        outline.BorderBrush = isFocused ? theme.AccentBrush : theme.GhostBrush;
        outline.BorderThickness = new Thickness(isFocused ? 2 : 1);
        magnifier.Foreground = isFocused ? theme.AccentBrush : theme.MutedBrush;
    }

    /// <summary>The field draws its own frame, so the text box inside has none in any state.</summary>
    private void RemoveFrame(ResourceDictionary resources)
    {
        string[] states = ["", "PointerOver", "Focused"];

        foreach (var state in states)
        {
            resources[$"TextControlBackground{state}"] = new SolidColorBrush(Colors.Transparent);
            resources[$"TextControlBorderBrush{state}"] = new SolidColorBrush(Colors.Transparent);
            resources[$"TextControlForeground{state}"] = theme.InkBrush;
            resources[$"TextControlPlaceholderForeground{state}"] = theme.MutedBrush;
        }

        resources["TextControlBorderThemeThicknessFocused"] = new Thickness(0);
    }
}
