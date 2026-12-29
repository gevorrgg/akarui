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
/// <remarks>
/// This file builds the page and its text; ReaderPage.HeaderButtons holds the header bar's buttons
/// and ReaderPage.Position keeps the reading position.
/// </remarks>
public sealed partial class ReaderPage
{
    private const double SmallestSize = 14;
    private const double LargestSize = 36;

    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly string uid;
    private readonly bool hiragana;
    private readonly Gtk.Box column = Ui.Column(0);
    private readonly Gtk.ScrolledWindow scroller;
    private readonly Adw.WindowTitle title = Adw.WindowTitle.New("", "");
    private readonly Gtk.ToggleButton finishedButton = Gtk.ToggleButton.New();
    private readonly Gtk.Label sizeLabel = Ui.Centered(Ui.Text(""));
    private readonly List<FuriganaParagraph> paragraphs = [];
    private ReadingDocument? document;
    private readonly Gtk.Box vocabulary = Ui.Column(6);
    private FuriganaParagraph? chosenParagraph;
    private uint positionTimer;
    private int lastRecordedParagraph = -1;
    private bool isUpdatingFinished;

    public ReaderPage(AppState app, INavigator navigator, string uid, bool hiragana)
    {
        this.app = app;
        this.navigator = navigator;
        this.uid = uid;
        this.hiragana = hiragana;

        var header = navigator.CreateHeaderBar("", title);
        header.PackEnd(CreateFinishedButton());
        header.PackEnd(CreateOptionsButton());
        header.PackEnd(CreateSelectionButton());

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
        toolbar.SetContent(Ui.Column(0, scroller, selectionBar));

        Page = Adw.NavigationPage.New(toolbar, "Reader");
    }

    public Adw.NavigationPage Page { get; }

    private ReadingState Reading => app.Reading;
    private Theme Theme => app.Theme;
    private ReadingPreferences Choices => app.Preferences.Reading;
    private double TextSize => Math.Clamp(Choices.TextSize, SmallestSize, LargestSize);
    private FuriganaMode Mode => hiragana ? FuriganaMode.None : FuriganaModes.FromRaw(Choices.Furigana);
    private bool IsFinished => Reading.Entry(uid)?.FinishedAt is not null;

    public void Leave()
    {
        RecordPositionNow();
    }

    public bool HandleKey(uint key, Gdk.ModifierType modifiers)
    {
        if (selection.IsActive && key == Gdk.Constants.KEY_Escape)
        {
            CloseSelection();
            return true;
        }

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
            document = await library.DocumentAsync(uid, hiragana);
            await Reading.RecordOpeningAsync(document.Summary);
            var preferences = Choices.WithHiraganaMode(uid, document.Summary.IsHiraganaMode);
            if (preferences != Choices)
            {
                app.SavePreferences(app.Preferences with { Reading = preferences });
            }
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
        _ = ShowVocabularyAsync(document.Summary);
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
        column.Append(vocabulary);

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
            shown.ShowSelection(selection.Range);
            shown.PieceChosen += (piece, startSentence) => _ = ChooseAsync(shown, piece, startSentence);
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

    /// <summary>Only offer a session when this text actually has words the engine can practise.</summary>
    private async Task ShowVocabularyAsync(ReadingTextSummary summary)
    {
        try
        {
            var study = await Reading.PracticeWordsAsync(app.Engine, summary);
            if (study is null)
            {
                return;
            }

            if (study.KanjiCount > 0)
            {
                vocabulary.Append(Ui.Muted($"{study.StrongKanji} / {study.KanjiCount} strong kanji"));
            }

            if (study.WordCount > 0)
            {
                vocabulary.Append(Ui.Muted($"{study.KnownWords} / {study.WordCount} words recalled"));
            }

            if (study.EligibleWords.Count == 0)
            {
                return;
            }

            var practice = Ui.TextButton("Practice words from this text", () =>
            {
                Reading.PendingText = uid;
                navigator.StartSession(focus: new SessionFocus(Words: study.EligibleWords));
            });
            vocabulary.Append(practice);
        }
        catch (Exception error) when (error is EngineException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            // Reading still works when optional vocabulary is unavailable.
        }
    }

    // Words

    private async Task ChooseAsync(FuriganaParagraph paragraph, ReadingPiece piece, bool startSentence)
    {
        if (document is null) return;
        if (selection.Select(document.Passages, piece, startSentence))
        {
            ShowSelection();
            return;
        }

        chosenParagraph?.ShowSelection(null);
        chosenParagraph = paragraph;
        paragraph.ShowSelection(piece.Range);

        await WordDialog.ShowAsync(app, navigator, piece);

        paragraph.ShowSelection(null);

        if (chosenParagraph == paragraph)
        {
            chosenParagraph = null;
        }
    }
}
