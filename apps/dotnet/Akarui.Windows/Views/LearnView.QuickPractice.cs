using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace Akarui.Windows.Views;

/// <summary>Learn and its dialog render the same four slots. Only the dashboard starts a session.</summary>
public sealed partial class LearnView
{
    private bool isEditingPins;
    private string? draggedPin;
    private readonly global::Windows.UI.ViewManagement.UISettings system = new();
    private bool AnimatePins => Theme.UsesAnimations && system.AnimationsEnabled;

    private StackPanel CreateQuickPractice(HomeState home)
    {
        var heading = Ui.Heading("Quick Practice", Theme);
        var library = home.QuickPracticeLibrary;
        var tiles = new Grid { Children = { CreatePracticeGrid(library?.Pinned ?? home.QuickPractice ?? []) } };
        var edit = Ui.TextButton("Edit", async (_, _) =>
        {
            if (library is null || isEditingPins) return;
            var saved = await EditPinsAsync(library);
            if (saved is null) return;
            library = saved;
            Motion.CrossfadeTo(tiles, CreatePracticeGrid(saved.Pinned), AnimatePins);
        });
        edit.IsEnabled = library is not null;
        edit.HorizontalAlignment = HorizontalAlignment.Right;
        var headingRow = new Grid { ColumnSpacing = 8 };
        headingRow.ColumnDefinitions.Add(new ColumnDefinition());
        headingRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(edit, 1);
        headingRow.Children.Add(heading);
        headingRow.Children.Add(edit);

        return Ui.Column(8, headingRow, tiles);
    }

    private PracticeGrid CreatePracticeGrid(IReadOnlyList<Practice> pins, Action<Button, int>? configure = null)
    {
        var grid = new PracticeGrid();
        for (var index = 0; index < pins.Count; index++)
        {
            var practice = pins[index];
            var label = new Grid { ColumnSpacing = 10 };
            label.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            label.ColumnDefinitions.Add(new ColumnDefinition());
            var title = Ui.Text(practice.Name, Theme);
            title.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(title, 1);
            label.Children.Add(ExerciseIcons.Category(practice.IconCategory));
            label.Children.Add(title);
            var tile = Ui.QuietButton(practice.Name, (_, _) =>
            {
                if (configure is null) Navigator.StartSession(focus: new SessionFocus(QuickId: practice.Id));
            });
            tile.Content = label;
            tile.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            tile.HorizontalAlignment = HorizontalAlignment.Stretch;
            tile.VerticalAlignment = VerticalAlignment.Stretch;
            tile.MinHeight = 64;
            tile.CornerRadius = new CornerRadius(Services.Theme.OptionRadius);
            tile.Padding = new Thickness(14, 8, 14, 8);
            AutomationProperties.SetName(tile, practice.Name);
            if (configure is null)
            {
                tile.IsEnabled = practice.Available;
                ToolTipService.SetToolTip(tile, practice.Available ? practice.Name : "Not currently available");
            }
            else
            {
                label.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var disclosure = new FontIcon { Glyph = "\uE70D", FontFamily = Theme.SymbolFont, FontSize = 12 };
                Grid.SetColumn(disclosure, 2);
                label.Children.Add(disclosure);
                configure(tile, index);
            }
            grid.Children.Add(tile);
        }
        return grid;
    }

    /// <summary>Open synchronously with the engine's menu from home, not a second engine round trip.</summary>
    private async Task<PracticeLibrary?> EditPinsAsync(PracticeLibrary library)
    {
        isEditingPins = true;
        var draft = new PracticePins(library);
        PracticeLibrary? saved = null;
        var error = Ui.Text("", Theme, Ui.CaptionSize, Theme.Missed);
        error.Visibility = Visibility.Collapsed;
        var gridHost = new Grid();
        var restore = new Button { Content = "Restore Defaults", HorizontalAlignment = HorizontalAlignment.Left };
        restore.Click += (_, _) =>
        {
            draft.RestoreDefaults();
            Refresh();
        };

        void Refresh(int? focusPosition = null)
        {
            restore.IsEnabled = !draft.IsDefault;
            var tiles = CreatePracticeGrid(draft.Pinned, (tile, index) =>
            {
                var help = $"Replace or move {draft.Pinned[index].Name} (Ctrl+arrows to move)";
                ToolTipService.SetToolTip(tile, help);
                AutomationProperties.SetHelpText(tile, help);
                tile.Flyout = CreatePinMenu(draft, index, () => Refresh(index));
                AttachReordering(tile, draft, index, position => Refresh(position));
                if (index == focusPosition) tile.Loaded += (_, _) => tile.Focus(FocusState.Keyboard);
            });
            Motion.CrossfadeTo(gridHost, tiles, AnimatePins);
        }

        Refresh();
        var column = Ui.Column(12,
            Ui.Centered(Ui.Heading("Quick Practice", Theme)),
            Ui.Centered(Ui.Muted("Choose an exercise or drag to reorder.", Theme)),
            gridHost, error, restore);
        var dialog = new ContentDialog
        {
            XamlRoot = Navigator.XamlRoot,
            RequestedTheme = Theme.ElementTheme,
            Content = new ScrollViewer { Content = column, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            PrimaryButtonText = "Done",
            CloseButtonText = "Cancel",
        }.OpeningSmoothly(AnimatePins);
        AutomationProperties.SetName(dialog, "Quick Practice");
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            try
            {
                saved = await App.Engine.SendAsync<PracticeLibrary>("quick.save", new { ids = draft.Ids });
            }
            catch (Exception failure)
            {
                args.Cancel = true;
                error.Text = failure.Message;
                error.Visibility = Visibility.Visible;
            }
            finally
            {
                deferral.Complete();
            }
        };
        try
        {
            await dialog.ShowAsync();
            return saved;
        }
        finally
        {
            draggedPin = null;
            isEditingPins = false;
        }
    }

    /// <summary>Use the standard attached flyout; only replacement names and the current check belong here.</summary>
    private static MenuFlyout CreatePinMenu(PracticePins draft, int index, Action refresh)
    {
        var menu = new MenuFlyout { Placement = FlyoutPlacementMode.Bottom };
        var pin = draft.Pinned[index];
        foreach (var choice in draft.ChoicesFor(index))
        {
            var option = new ToggleMenuFlyoutItem { Text = choice.Name, IsChecked = choice.Id == pin.Id };
            option.Click += (_, _) =>
            {
                if (choice.Id == pin.Id)
                {
                    option.IsChecked = true;
                    return;
                }
                draft.Replace(index, choice);
                refresh();
            };
            menu.Items.Add(option);
        }
        return menu;
    }

    /// <summary>Only drags from this dialog are accepted; the system supplies the drag visual.</summary>
    private void AttachReordering(Button tile, PracticePins draft, int index, Action<int> refresh)
    {
        tile.PreviewKeyDown += (_, args) =>
        {
            var control = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control);
            if (!control.HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down)) return;
            var destination = args.Key switch
            {
                VirtualKey.Left when index % 2 == 1 => index - 1,
                VirtualKey.Right when index % 2 == 0 => index + 1,
                VirtualKey.Up when index >= 2 => index - 2,
                VirtualKey.Down when index < 2 => index + 2,
                _ => index,
            };
            if (destination == index) return;
            args.Handled = true;
            draft.Move(draft.Pinned[index].Id, destination);
            refresh(destination);
        };

        // Paint focus on the button's own border, not a second rectangular focus adorner.
        var border = tile.BorderBrush;
        var choosing = false;
        void UpdateFocus() => tile.BorderBrush = choosing || tile.FocusState == FocusState.Keyboard ? Theme.AccentBrush : border;
        tile.UseSystemFocusVisuals = false;
        tile.BorderThickness = new Thickness(2);
        tile.GotFocus += (_, _) => UpdateFocus();
        tile.LostFocus += (_, _) => UpdateFocus();
        tile.Flyout.Opened += (_, _) => { choosing = true; UpdateFocus(); };
        tile.Flyout.Closed += (_, _) => { choosing = false; UpdateFocus(); };
        tile.CanDrag = true;
        tile.AllowDrop = true;
        tile.DragStarting += (_, args) =>
        {
            draggedPin = draft.Pinned[index].Id;
            args.Data.SetText(draggedPin);
            args.Data.RequestedOperation = DataPackageOperation.Move;
        };
        tile.DragOver += (_, args) =>
        {
            if (draggedPin is null) return;
            tile.BorderBrush = Theme.AccentBrush;
            args.AcceptedOperation = DataPackageOperation.Move;
        };
        tile.DragLeave += (_, _) => UpdateFocus();
        tile.DropCompleted += (_, _) => draggedPin = null;
        tile.Drop += (_, args) =>
        {
            UpdateFocus();
            if (draggedPin is null) return;
            args.AcceptedOperation = DataPackageOperation.Move;
            draft.Move(draggedPin, index);
            draggedPin = null;
            refresh(index);
        };
    }
}
