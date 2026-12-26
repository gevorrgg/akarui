using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace Akarui.Windows.Views;

/// <summary>Practice launches immediately. Editing changes shortcuts, never ratings or the study route.</summary>
public sealed partial class LearnView
{
    private bool isEditingPins;
    private bool isSavingPins;

    private StackPanel CreateQuickPractice(HomeState home)
    {
        var heading = Ui.Heading("Quick Practice", Theme);
        var edit = Ui.TextButton("Edit", async (_, _) => await EditPinsAsync());
        edit.HorizontalAlignment = HorizontalAlignment.Right;
        var headingRow = new Grid { ColumnSpacing = 8 };
        headingRow.ColumnDefinitions.Add(new ColumnDefinition());
        headingRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(edit, 1);
        headingRow.Children.Add(heading);
        headingRow.Children.Add(edit);
        var tiles = new PracticeGrid();

        foreach (var practice in home.QuickPractice ?? [])
        {
            var content = new Grid { ColumnSpacing = 10 };
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition());
            var icon = ExerciseIcons.Category(practice.IconCategory);
            var title = Ui.Text(practice.Name, Theme);
            title.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(title, 1);
            content.Children.Add(icon);
            content.Children.Add(title);

            var tile = Ui.QuietButton(practice.Name, (_, _) => Navigator.StartSession(focus: new SessionFocus(QuickId: practice.Id)));
            tile.Content = content;
            tile.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            tile.HorizontalAlignment = HorizontalAlignment.Stretch;
            tile.VerticalAlignment = VerticalAlignment.Stretch;
            tile.MinHeight = 64;
            tile.Padding = new Thickness(14, 8, 14, 8);
            tile.IsEnabled = practice.Available;
            AutomationProperties.SetName(tile, practice.Name);
            ToolTipService.SetToolTip(tile, practice.Available ? practice.Name : "Not currently available");
            tiles.Children.Add(tile);
        }

        return Ui.Column(8, headingRow, tiles);
    }

    private async Task EditPinsAsync()
    {
        var library = await App.Engine.SendAsync<PracticeLibrary>("quick.list");
        var draft = new PracticePins(library);
        isEditingPins = true;
        var slots = Ui.Column(6);
        var done = Ui.PrimaryButton("Done", async (_, _) => await SavePinsAsync(draft));
        var cancel = Ui.QuietButton("Cancel", async (_, _) => await LoadAsync());
        var restore = Ui.TextButton("Restore Defaults", (_, _) =>
        {
            draft.RestoreDefaults();
            ShowSlots();
        });

        void ShowSlots()
        {
            slots.Children.Clear();
            slots.Children.Add(Ui.Muted("Choose a shortcut to replace it. Drag or use the arrows to reorder.", Theme));

            for (var index = 0; index < draft.Pinned.Count; index++)
            {
                slots.Children.Add(CreatePinRow(draft, index, ShowChoices, ShowSlots));
            }
        }

        void ShowChoices(int index)
        {
            slots.Children.Clear();
            var back = Ui.TextButton("Back", (_, _) => ShowSlots());
            slots.Children.Add(Ui.Row(12, back, Ui.Heading($"Replace {draft.Pinned[index].Name}", Theme)));

            foreach (var choice in draft.Available)
            {
                slots.Children.Add(PracticeChoice(choice.Name, () =>
                {
                    draft.Replace(index, choice);
                    ShowSlots();
                }));
            }
        }

        ShowSlots();
        var actions = new WrapPanel { Spacing = 8, Children = { done, cancel, restore } };
        var page = Ui.Column(14, Ui.Heading("Edit Quick Practice", Theme), actions, slots);
        Content = CreatePage(page, 640);
    }

    private Button PracticeChoice(string title, Action choose)
    {
        var button = Ui.QuietButton(title, (_, _) => choose());
        button.Content = Ui.Text(title, Theme);
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        AutomationProperties.SetName(button, title);

        return button;
    }

    private Grid CreatePinRow(PracticePins draft, int index, Action<int> showChoices, Action refresh)
    {
        var pin = draft.Pinned[index];

        void Move(int destination)
        {
            draft.Move(pin.Id, destination);
            refresh();
        }

        var title = pin.Available ? pin.Name : $"{pin.Name} · Unavailable";
        var up = Ui.QuietButton("↑", (_, _) => Move(index - 1));
        var down = Ui.QuietButton("↓", (_, _) => Move(index + 1));
        var replace = PracticeChoice(title, () => showChoices(index));
        up.IsEnabled = index > 0;
        down.IsEnabled = index + 1 < draft.Pinned.Count;
        AutomationProperties.SetName(up, $"Move {pin.Name} up");
        AutomationProperties.SetName(down, $"Move {pin.Name} down");

        var row = new Grid { ColumnSpacing = 6, AllowDrop = true };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var grip = Ui.Text("☰", Theme);
        grip.Padding = new Thickness(6);
        ToolTipService.SetToolTip(grip, $"Drag to reorder {pin.Name}");
        grip.VerticalAlignment = VerticalAlignment.Center;
        grip.CanDrag = true;
        grip.DragStarting += (_, args) =>
        {
            args.Data.SetText(pin.Id);
            args.Data.RequestedOperation = DataPackageOperation.Move;
        };
        row.DragOver += (_, args) => args.AcceptedOperation = DataPackageOperation.Move;
        row.Drop += async (_, args) =>
        {
            if (args.DataView.Contains(StandardDataFormats.Text))
            {
                draft.Move(await args.DataView.GetTextAsync(), index);
                refresh();
            }
        };
        var actions = Ui.Row(6, up, down);
        Grid.SetColumn(replace, 1);
        Grid.SetColumn(actions, 2);
        row.Children.Add(replace);
        row.Children.Add(grip);
        row.Children.Add(actions);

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
