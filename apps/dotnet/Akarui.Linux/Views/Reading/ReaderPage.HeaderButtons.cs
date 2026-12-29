using System.Globalization;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Shared.Reading;

namespace Akarui.Linux.Views.Reading;

/// <summary>The buttons in the reader's header bar: marking the text as read, and the text size and furigana options.</summary>
public sealed partial class ReaderPage
{
    private Gtk.Widget CreateFinishedButton()
    {
        finishedButton.SetIconName("object-select-symbolic");
        finishedButton.SetSensitive(false);
        finishedButton.OnToggled += (_, _) =>
        {
            if (!isUpdatingFinished)
            {
                _ = SetFinishedAsync(finishedButton.GetActive());
            }
        };

        return finishedButton;
    }

    private void ShowFinished()
    {
        isUpdatingFinished = true;
        finishedButton.SetSensitive(document is not null);
        finishedButton.SetActive(IsFinished);
        finishedButton.SetTooltipText(IsFinished ? "Read. Click to Mark It Unread" : "Mark as Read");
        isUpdatingFinished = false;
    }

    private async Task SetFinishedAsync(bool isFinished)
    {
        await Reading.SetFinishedAsync(uid, isFinished);
        ShowFinished();

        if (document is not null)
        {
            BuildFooterButton();
        }
    }

    /// <summary>As in a reading app: the look of the text in one menu, size and furigana.</summary>
    private Gtk.Widget CreateOptionsButton()
    {
        var furiganaTitle = Ui.Muted("Furigana", "caption-text");
        furiganaTitle.SetMarginTop(6);
        var content = hiragana
            ? Ui.Column(6, TextSizeStepper())
            : Ui.Column(6, TextSizeStepper(), Gtk.Separator.New(Gtk.Orientation.Horizontal), furiganaTitle, FuriganaChoices());
        content.SetMarginTop(8);
        content.SetMarginBottom(8);
        content.SetMarginStart(8);
        content.SetMarginEnd(8);

        var popover = Gtk.Popover.New();
        popover.SetChild(content);

        var button = Gtk.MenuButton.New();
        button.SetIconName(Ui.Icons.TextOptions);
        button.SetTooltipText("Text Options");
        button.SetPopover(popover);

        return button;
    }

    /// <summary>Smaller, the size in points, Larger.</summary>
    private Gtk.Box TextSizeStepper()
    {
        var smaller = Ui.IconButton("zoom-out-symbolic", "Smaller Text (Ctrl+−)", () => ChangeSize(-2));
        var larger = Ui.IconButton("zoom-in-symbolic", "Larger Text (Ctrl++)", () => ChangeSize(2));
        sizeLabel.SetSizeRequest(48, -1);
        sizeLabel.AddCssClass("numeric");
        ShowSize();

        var stepper = Ui.Row(4, smaller, sizeLabel, larger);
        stepper.SetHalign(Gtk.Align.Center);

        return stepper;
    }

    /// <summary>A radio button per furigana mode; choosing one saves it and lays the text out again.</summary>
    private Gtk.Box FuriganaChoices()
    {
        var choices = Ui.Column(2);
        Gtk.CheckButton? radioGroup = null;

        foreach (var mode in Enum.GetValues<FuriganaMode>())
        {
            var radio = Gtk.CheckButton.NewWithLabel(mode.Label());
            radio.SetGroup(radioGroup);
            radioGroup ??= radio;
            radio.SetActive(mode == Mode);
            radio.OnToggled += (_, _) =>
            {
                var isNewlyChosen = radio.GetActive() && mode != Mode;

                if (isNewlyChosen)
                {
                    app.SavePreferences(app.Preferences with { Reading = Choices with { Furigana = mode.Raw() } });
                    RebuildKeepingPosition();
                }
            };
            choices.Append(radio);
        }

        return choices;
    }

    private void ShowSize() => sizeLabel.SetText(((int)TextSize).ToString(CultureInfo.InvariantCulture));

    private void ChangeSize(double change)
    {
        var size = Math.Clamp(TextSize + change, SmallestSize, LargestSize);

        if (size == TextSize)
        {
            return;
        }

        app.SavePreferences(app.Preferences with { Reading = Choices with { TextSize = size } });
        ShowSize();
        RebuildKeepingPosition();
    }
}
