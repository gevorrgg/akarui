using Akarui.Linux.Controls;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// The rows of Exercise Settings: a switch, a number, a choice and a slider. Each reports a change
/// through the action it is given; numbers and sliders report only once the value rests.
/// </summary>
public static class SettingRows
{
    /// <summary>How long a number must rest after − or + before it is saved.</summary>
    private const uint NumberRestMilliseconds = 400;

    /// <summary>How long a slider must rest before it is saved.</summary>
    private const uint SliderRestMilliseconds = 450;

    public static Adw.SwitchRow SwitchRow(string title, string detail, bool isOn, Action<bool> change)
    {
        var row = Adw.SwitchRow.New();
        row.SetTitle(Ui.Escape(title));
        row.SetSubtitle(Ui.Escape(detail));
        row.SetActive(isOn);
        row.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() == "active")
            {
                change(row.GetActive());
            }
        };

        return row;
    }

    /// <summary>A number with − and +, saved when it rests, not at every step of a held button.</summary>
    public static Adw.SpinRow NumberRow(string title, string detail, int value, int minimum, int maximum, int step, Action<int> change)
    {
        var row = Adw.SpinRow.NewWithRange(minimum, maximum, step);
        row.SetTitle(Ui.Escape(title));
        row.SetSubtitle(Ui.Escape(detail));
        row.SetValue(value);

        var rest = new RestingValue(value, NumberRestMilliseconds, change);
        row.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() == "value")
            {
                rest.Changed(() => (int)row.GetValue());
            }
        };

        return row;
    }

    /// <summary>A menu of choices; the line under the title describes the one chosen.</summary>
    public static Adw.ComboRow ChoiceRow(string title, IReadOnlyList<NamedChoice> choices, string value, Action<string> change)
    {
        var row = Adw.ComboRow.New();
        row.SetTitle(Ui.Escape(title));
        row.SetModel(Gtk.StringList.New(choices.Select(choice => choice.Label).ToArray()));
        var chosenIndex = choices.ToList().FindIndex(choice => choice.Value == value);
        row.SetSelected((uint)Math.Max(0, chosenIndex));
        row.SetSubtitle(Ui.Escape(chosenIndex >= 0 ? choices[chosenIndex].Description : ""));
        row.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() != "selected")
            {
                return;
            }

            var index = (int)row.GetSelected();
            var isAnotherChoice = index >= 0 && index < choices.Count && choices[index].Value != value;

            if (isAnotherChoice)
            {
                value = choices[index].Value;
                row.SetSubtitle(Ui.Escape(choices[index].Description));
                change(value);
            }
        };

        return row;
    }

    /// <summary>A slider up to 100 that saves once it rests, with its value beside the title.</summary>
    /// <param name="format">How the value beside the title reads, such as "50%".</param>
    public static Adw.PreferencesRow SliderRow(string title, string detail, int value, int? recommended, int minimum, int step, Func<int, string> format, Action<int> commit)
    {
        var valueLabel = Ui.Text(format(value));
        valueLabel.AddCssClass("numeric");
        valueLabel.SetValign(Gtk.Align.Center);

        var titleLabel = Ui.Text(title);
        titleLabel.SetHexpand(true);
        var heading = Ui.Row(12, titleLabel, valueLabel);
        var column = Ui.Column(2, heading);

        if (detail.Length > 0)
        {
            column.Append(Ui.Muted(detail, "caption-text"));
        }

        var scale = Gtk.Scale.NewWithRange(Gtk.Orientation.Horizontal, minimum, 100, step);
        scale.SetValue(value);
        scale.SetDrawValue(false);
        scale.SetTooltipText(title);
        Ui.PassScrollingOn(scale);
        column.Append(scale);
        column.SetMarginTop(10);
        column.SetMarginBottom(6);
        column.SetMarginStart(12);
        column.SetMarginEnd(12);

        var rest = new RestingValue(value, SliderRestMilliseconds, commit);
        if (recommended is int target && SliderSetting.ShareRecommendationText(target) is string recommendation)
        {
            var reset = Ui.TextButton(recommendation, () =>
            {
                // A weight of zero means turn off the category, not its minimum slider position.
                if (target >= minimum)
                {
                    scale.SetValue(target);
                }

                rest.Restore(target);
            });
            reset.SetHalign(Gtk.Align.Start);
            reset.SetTooltipText($"Reset {title} to the recommended value");
            column.Append(reset);
        }

        scale.OnValueChanged += (_, _) =>
        {
            var current = RoundToStep(scale.GetValue(), step);
            valueLabel.SetText(format(current));
            rest.Changed(() => current);
        };

        var row = Adw.PreferencesRow.New();
        row.SetTitle(Ui.Escape(title));
        row.SetActivatable(false);
        row.SetChild(column);

        return row;
    }

    private static int RoundToStep(double value, int step) => (int)(Math.Round(value / step) * step);

    /// <summary>
    /// Waits until a value has stopped changing for a moment, then reports it once if it differs
    /// from the value last reported.
    /// </summary>
    private sealed class RestingValue(int savedValue, uint restMilliseconds, Action<int> report)
    {
        private uint pendingTimer;

        /// <summary>Starts the wait again; when it ends, the current value is read and reported if new.</summary>
        public void Changed(Func<int> readCurrentValue)
        {
            if (pendingTimer != 0)
            {
                GLib.Functions.SourceRemove(pendingTimer);
            }

            pendingTimer = GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, restMilliseconds, () =>
            {
                pendingTimer = 0;
                ReportIfNew(readCurrentValue());

                return false;
            });
        }

        public void Restore(int value)
        {
            if (pendingTimer != 0)
            {
                GLib.Functions.SourceRemove(pendingTimer);
                pendingTimer = 0;
            }

            ReportIfNew(value);
        }

        private void ReportIfNew(int currentValue)
        {
            if (currentValue == savedValue)
            {
                return;
            }

            savedValue = currentValue;
            report(currentValue);
        }
    }
}
