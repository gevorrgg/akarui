using Akarui.Linux.Controls;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>The groups and rows Exercises is built from: rows that start a session and rows that open a page.</summary>
public static class ExerciseRows
{
    /// <summary>The line under an exercise's name, or why it cannot be started on this device.</summary>
    public const string NeedsJapaneseVoice = "Needs a Japanese voice on this device";

    public static Adw.PreferencesGroup Group(string title)
    {
        var group = Adw.PreferencesGroup.New();
        group.SetTitle(Ui.Escape(title));

        return group;
    }

    /// <summary>A group with a note under it, as the Mac's sections have.</summary>
    public static Gtk.Box Section(Gtk.Widget group, string footer)
    {
        var note = Ui.Muted(footer, "caption-text");
        note.SetMarginStart(4);

        return Ui.Column(8, group, note);
    }

    /// <summary>A row that starts something when clicked: its icon, what it is, a badge, and a play sign.</summary>
    public static Adw.ActionRow LaunchRow(Gtk.Widget icon, string title, string detail, string? badge, Action start)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(title));
        row.SetSubtitle(Ui.Escape(detail));
        row.AddPrefix(icon);

        if (badge is not null)
        {
            var badgeLabel = Gtk.Label.New(badge);
            badgeLabel.AddCssClass("launch-badge");
            badgeLabel.SetValign(Gtk.Align.Center);
            row.AddSuffix(badgeLabel);
        }

        var play = Gtk.Image.NewFromIconName(Ui.Icons.Play);
        play.AddCssClass("launch-play");
        play.SetPixelSize(12);
        row.AddSuffix(play);
        row.SetActivatable(true);
        row.SetTooltipText($"Start {title}");
        row.OnActivated += (_, _) => start();

        return row;
    }

    /// <summary>What a launch row says under an exercise: its description, else what it trains.</summary>
    public static string LaunchDetail(ExerciseInfo exercise)
    {
        if (!exercise.CanBeHeard)
        {
            return NeedsJapaneseVoice;
        }

        return exercise.Description.Length > 0 ? exercise.Description : exercise.Trains;
    }
}

/// <summary>A row that opens a page: what it is, and its current value beside the arrow.</summary>
public sealed class LinkRow
{
    private readonly Gtk.Label valueLabel;

    public LinkRow(string title, string detail, string value, Action open)
    {
        Row = Adw.ActionRow.New();
        Row.SetTitle(Ui.Escape(title));
        Row.SetSubtitle(Ui.Escape(detail));
        Row.SetActivatable(true);
        valueLabel = Ui.Muted(value);
        valueLabel.SetWrap(false);
        Row.AddSuffix(valueLabel);
        Row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));
        Row.OnActivated += (_, _) => open();
    }

    public Adw.ActionRow Row { get; }

    /// <summary>Shows a new value beside the arrow, after the page it opens changed it.</summary>
    public void ShowValue(string value) => valueLabel.SetText(value);
}

/// <summary>
/// The heart or the thumbs-down beside an exercise: outlined when not chosen, filled and coloured
/// when chosen.
/// </summary>
public sealed class PreferenceButton
{
    private readonly string iconName;
    private readonly string verb;
    private readonly string chosenCssClass;

    /// <param name="iconName">The symbol, without "-symbolic"; its filled form ends in "-filled".</param>
    /// <param name="verb">"Like" or "Dislike", for the tooltip.</param>
    /// <param name="chosenCssClass">The style class that colours the chosen symbol.</param>
    public PreferenceButton(string iconName, string verb, string chosenCssClass)
    {
        this.iconName = iconName;
        this.verb = verb;
        this.chosenCssClass = chosenCssClass;
        Button = Gtk.Button.NewFromIconName($"{iconName}-symbolic");
        Button.AddCssClass("flat");
        Button.AddCssClass("circular");
        Button.AddCssClass("preference");
        Button.SetValign(Gtk.Align.Center);
    }

    public Gtk.Button Button { get; }

    public void Show(bool isChosen, string exerciseName)
    {
        Button.SetIconName(isChosen ? $"{iconName}-filled-symbolic" : $"{iconName}-symbolic");
        Button.SetTooltipText(isChosen ? $"{verb}d “{exerciseName}”. Click to undo." : $"{verb} “{exerciseName}”");

        if (isChosen)
        {
            Button.AddCssClass(chosenCssClass);
        }
        else
        {
            Button.RemoveCssClass(chosenCssClass);
        }
    }
}
