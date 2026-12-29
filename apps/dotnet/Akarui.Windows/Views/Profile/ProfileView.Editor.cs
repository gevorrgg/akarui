using Akarui.Shared;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Views;

/// <summary>A transient editor. All actions except Save change only its draft.</summary>
public sealed partial class ProfileView
{
    private async Task EditProfileAsync()
    {
        var draft = new ProfileDraft(App.Identity.Current);
        var avatar = new AvatarImage();
        var picture = Ui.Centered(new Grid());
        var remove = new HyperlinkButton { Content = "Remove Photo" };
        var choose = new HyperlinkButton { Content = "Change Photo" };
        var actions = Ui.Centered(Ui.Row(8, choose, remove));
        var name = new TextBox { Text = draft.Name, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(name, "Name");
        var dice = new Button { Content = DiceIcon(), Padding = new Thickness(6) };
        AutomationProperties.SetName(dice, "Suggest another name");
        ToolTipService.SetToolTip(dice, "Suggest another name");
        var entry = new Grid { ColumnSpacing = 8 };
        entry.ColumnDefinitions.Add(new ColumnDefinition());
        entry.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(dice, 1);
        entry.Children.Add(name);
        entry.Children.Add(dice);
        var error = Ui.Text("", Theme, Ui.CaptionSize, Theme.Missed);
        error.Visibility = Visibility.Collapsed;
        var column = Ui.Column(12, picture, actions, Ui.Text("Name", Theme), entry, error);
        var dialog = new ContentDialog
        {
            Title = "Edit Profile",
            XamlRoot = Navigator.XamlRoot,
            RequestedTheme = Theme.ElementTheme,
            Content = column,
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
        }.OpeningSmoothly(Theme.UsesAnimations);

        void UpdatePreview()
        {
            picture.Children.Clear();
            picture.Children.Add(avatar.Create(draft.Name, draft.Photo ?? draft.Illustration, 80));
            remove.Visibility = draft.Photo is null ? Visibility.Collapsed : Visibility.Visible;
        }

        async Task RunAsync(Func<Task> action)
        {
            error.Visibility = Visibility.Collapsed;
            name.IsEnabled = choose.IsEnabled = remove.IsEnabled = dice.IsEnabled = false;
            dialog.IsPrimaryButtonEnabled = false;
            try
            {
                await action();
                UpdatePreview();
            }
            catch (Exception failure)
            {
                error.Text = failure.Message;
                error.Visibility = Visibility.Visible;
            }
            finally
            {
                name.IsEnabled = choose.IsEnabled = remove.IsEnabled = dice.IsEnabled = true;
                dialog.IsPrimaryButtonEnabled = draft.CanSave;
            }
        }

        UpdatePreview();
        name.TextChanged += (_, _) =>
        {
            draft.Name = name.Text;
            dialog.IsPrimaryButtonEnabled = draft.CanSave && name.IsEnabled;
        };
        dice.Click += async (_, _) => await RunAsync(async () =>
        {
            await App.Identity.SuggestAsync(draft);
            name.Text = draft.Name;
        });
        choose.Click += async (_, _) => await RunAsync(async () =>
        {
            if (await AvatarImage.ChoosePhotoAsync(Navigator.WindowHandle) is { } photo) draft.Photo = photo;
        });
        remove.Click += (_, _) =>
        {
            draft.Photo = null;
            UpdatePreview();
        };
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            try
            {
                await App.Identity.SaveAsync(draft);
                RefreshIdentity();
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
        await dialog.ShowAsync();
    }

    /// <summary>Segoe Fluent has no die face. Use the native vector primitives with the palette ink.</summary>
    private Border DiceIcon()
    {
        var dots = new Grid { Width = 12, Height = 12 };
        foreach (var (horizontal, vertical) in new[]
        {
            (HorizontalAlignment.Left, VerticalAlignment.Top), (HorizontalAlignment.Right, VerticalAlignment.Top),
            (HorizontalAlignment.Center, VerticalAlignment.Center),
            (HorizontalAlignment.Left, VerticalAlignment.Bottom), (HorizontalAlignment.Right, VerticalAlignment.Bottom),
        })
        {
            dots.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse
            {
                Width = 2.5, Height = 2.5, Fill = Theme.InkBrush, HorizontalAlignment = horizontal, VerticalAlignment = vertical,
            });
        }

        return new Border { Child = dots, Padding = new Thickness(2), CornerRadius = new CornerRadius(4),
            BorderBrush = Theme.InkBrush, BorderThickness = new Thickness(1.5) };
    }
}
