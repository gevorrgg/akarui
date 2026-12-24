using System.Globalization;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Shared.Reading;

namespace Akarui.Linux.Views.Reading;

/// <summary>
/// The reading experience: one text, paragraph by paragraph, with furigana over its words. Clicking a
/// word shows it and its kanji, which can be added to My list; the header bar holds the text options
/// (size and furigana) and Mark as Read. The reader remembers where the learner was.
/// </summary>
public sealed class ReaderPage
{
    private const double SmallestSize = 14;
    private const double LargestSize = 36;

    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly string uid;
    private readonly Gtk.Box column = Ui.Column(0);
    private readonly Gtk.ScrolledWindow scroller;
    private readonly Adw.WindowTitle title = Adw.WindowTitle.New("", "");
    private readonly Gtk.ToggleButton finishedButton = Gtk.ToggleButton.New();
    private readonly Gtk.Label sizeLabel = Ui.Centered(Ui.Text(""));
    private readonly List<FuriganaParagraph> paragraphs = [];
    private ReadingDocument? document;
    private FuriganaParagraph? chosenParagraph;
    private uint positionTimer;
    private int lastRecordedParagraph = -1;
    private bool isUpdatingFinished;

    public ReaderPage(AppState app, INavigator navigator, string uid)
    {
        this.app = app;
        this.navigator = navigator;
        this.uid = uid;

        var header = navigator.CreateHeaderBar("", title);
        header.PackEnd(CreateFinishedButton());
        header.PackEnd(CreateOptionsButton());

        column.SetMarginTop(16);
        column.SetMarginBottom(40);
        column.SetMarginStart(24);
        column.SetMarginEnd(24);

        var clamp = Adw.Clamp.New();
        clamp.SetMaximumSize(760);
        clamp.SetTighteningThreshold(600);
        clamp.SetChild(column);

        scroller = Gtk.ScrolledWindow.New();
        scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        scroller.SetChild(clamp);
        scroller.SetVexpand(true);
        scroller.GetVadjustment()!.OnValueChanged += (_, _) => RecordPositionSoon();

        var spinner = Gtk.Spinner.New();
        spinner.SetSizeRequest(32, 32);
        spinner.SetValign(Gtk.Align.Center);
        spinner.SetVexpand(true);
        spinner.Start();
        column.Append(spinner);

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(scroller);

        Page = Adw.NavigationPage.New(toolbar, "Reader");
    }

    public Adw.NavigationPage Page { get; }

    private ReadingState Reading => app.Reading;
    private Theme Theme => app.Theme;
    private ReadingPreferences Choices => app.Preferences.Reading;
    private double TextSize => Math.Clamp(Choices.TextSize, SmallestSize, LargestSize);
    private FuriganaMode Mode => FuriganaModes.FromRaw(Choices.Furigana);
    private bool IsFinished => Reading.Entry(uid)?.FinishedAt is not null;

    public void Leave()
    {
        RecordPositionNow();
    }

    public bool HandleKey(uint key, Gdk.ModifierType modifiers)
    {
        var isControl = (modifiers & Gdk.ModifierType.ControlMask) != 0;

        if (isControl && key is Gdk.Constants.KEY_plus or Gdk.Constants.KEY_equal)
        {
            ChangeSize(2);

            return true;
        }

        if (isControl && key == Gdk.Constants.KEY_minus)
        {
            ChangeSize(-2);

            return true;
        }

        return false;
    }

    public async Task LoadAsync()
    {
        try
        {
            await Reading.OpenAsync();
            var library = Reading.Library ?? throw new InvalidOperationException(Reading.Problem ?? "The reading library cannot be opened.");
            document = await library.DocumentAsync(uid);
            await Reading.RecordOpeningAsync(document.Summary);
        }
        catch (Exception error) when (error is InvalidOperationException or IOException or Microsoft.Data.Sqlite.SqliteException)
        {
            var status = Adw.StatusPage.New();
            status.SetIconName(Ui.Icons.Reading);
            status.SetTitle("This Text Cannot Be Opened");
            status.SetDescription(error.Message);
            Ui.RemoveAllChildren(column);
            column.Append(status);

            return;
        }

        title.SetTitle(document.Summary.Title);
        Page.SetTitle(document.Summary.Title);
        ShowFinished();
        BuildText();
        RestorePosition();
    }

    // Header bar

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
        var content = Ui.Column(6, TextSizeStepper(), Gtk.Separator.New(Gtk.Orientation.Horizontal), furiganaTitle, FuriganaChoices());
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

    // The text

    private Gtk.Box? footerButtonHost;

    private void BuildText()
    {
        if (document is null)
        {
            return;
        }

        Ui.RemoveAllChildren(column);
        paragraphs.Clear();
        column.SetSpacing((int)Math.Round(TextSize * 0.7));
        column.Append(ReaderTextFrame.Header(document, Reading, Theme, TextSize));

        foreach (var paragraph in document.Paragraphs)
        {
            if (paragraph.IsBlank)
            {
                column.Append(BlankLineGap());
                // Keeps the indexes in step with the document's paragraphs, which the saved position counts.
                paragraphs.Add(null!);

                continue;
            }

            var shown = new FuriganaParagraph(paragraph, Theme, TextSize, Mode, Reading.Profile);
            shown.PieceChosen += piece => _ = ChooseAsync(shown, piece);
            paragraphs.Add(shown);
            column.Append(shown.Area);
        }

        column.Append(CreateFooter(document));
    }

    /// <summary>Shows Mark as Read, or Read once the text is marked, in the footer under the text.</summary>
    private void BuildFooterButton()
    {
        if (footerButtonHost is null)
        {
            return;
        }

        Ui.RemoveAllChildren(footerButtonHost);
        var button = Ui.ToolButton("object-select-symbolic", IsFinished ? "Read" : "Mark as Read", () => _ = SetFinishedAsync(!IsFinished));
        button.AddCssClass("suggested-action");
        button.SetHalign(Gtk.Align.Start);
        footerButtonHost.Append(button);
    }

    /// <summary>As on the Mac: a short gap, the column's spacing adds the rest.</summary>
    private Gtk.Box BlankLineGap()
    {
        var gap = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
        gap.SetSizeRequest(-1, (int)Math.Round(TextSize * 0.4));

        return gap;
    }

    private Gtk.Widget CreateFooter(ReadingDocument opened)
    {
        footerButtonHost = Ui.Column(0);
        BuildFooterButton();

        return ReaderTextFrame.Footer(opened, footerButtonHost);
    }

    // Position

    private int FirstVisibleParagraph()
    {
        var top = scroller.GetVadjustment()!.GetValue();

        for (var index = 0; index < paragraphs.Count; index++)
        {
            var widget = (Gtk.Widget?)paragraphs[index]?.Area;

            if (widget is null)
            {
                continue;
            }

            if (widget.ComputePoint(column, new Graphene.Point(), out var point) && point.Y + widget.GetHeight() > top)
            {
                return index;
            }
        }

        return Math.Max(0, paragraphs.Count - 1);
    }

    private void RecordPositionSoon()
    {
        if (positionTimer != 0)
        {
            GLib.Functions.SourceRemove(positionTimer);
        }

        positionTimer = GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, 600, () =>
        {
            positionTimer = 0;
            RecordPositionNow();

            return false;
        });
    }

    private void RecordPositionNow()
    {
        if (document is null || paragraphs.Count == 0)
        {
            return;
        }

        var paragraph = FirstVisibleParagraph();

        if (paragraph != lastRecordedParagraph)
        {
            lastRecordedParagraph = paragraph;
            _ = Reading.RecordPositionAsync(uid, paragraph);
        }
    }

    /// <summary>Back where the learner left off, once the paragraphs have their sizes.</summary>
    private void RestorePosition()
    {
        var paragraph = Reading.Entry(uid)?.Paragraph ?? 0;

        if (paragraph > 0)
        {
            ScrollToParagraphWhenLaidOut(paragraph);
        }
    }

    private void ScrollToParagraphWhenLaidOut(int paragraph, int attempts = 0)
    {
        GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, 60, () =>
        {
            var target = (Gtk.Widget?)paragraphs.ElementAtOrDefault(paragraph)?.Area;

            if (target is not null && target.ComputePoint(column, new Graphene.Point(), out var point) && point.Y > 0)
            {
                scroller.GetVadjustment()!.SetValue(point.Y);
                lastRecordedParagraph = paragraph;
            }
            else if (attempts < 20)
            {
                ScrollToParagraphWhenLaidOut(paragraph, attempts + 1);
            }

            return false;
        });
    }

    private void RebuildKeepingPosition()
    {
        var paragraph = FirstVisibleParagraph();
        BuildText();

        if (paragraph > 0)
        {
            ScrollToParagraphWhenLaidOut(paragraph);
        }
    }

    // Words

    private async Task ChooseAsync(FuriganaParagraph paragraph, ReadingPiece piece)
    {
        chosenParagraph?.ShowChosen(null);
        chosenParagraph = paragraph;
        paragraph.ShowChosen(piece);

        await WordDialog.ShowAsync(app, navigator, piece);

        paragraph.ShowChosen(null);

        if (chosenParagraph == paragraph)
        {
            chosenParagraph = null;
        }
    }
}
