using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Controls;

/// <summary>
/// A short look at a character, word or deck while its tile is held down, as on the Mac: the page dims
/// and the card grows in its middle; it folds away as soon as the tile is let go. Holding never opens
/// the tile, and the card has nothing to click, since it is gone once the press ends.
/// </summary>
public sealed class PeekLayer
{
    private const uint ClosingMilliseconds = 180;

    private readonly Gtk.Box dim = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
    private readonly Gtk.Box cardHost = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
    private int holdNumber;
    private uint closingTimer;
    private bool usesAnimations;

    public PeekLayer(Gtk.Widget page)
    {
        Widget = Gtk.Overlay.New();
        Widget.SetChild(page);

        dim.AddCssClass("peek-dim");
        dim.SetCanTarget(false);
        dim.SetVisible(false);
        Widget.AddOverlay(dim);

        // Keep the shadow in the page overlay, not in a clipped list row or its scroller.
        cardHost.SetOverflow(Gtk.Overflow.Visible);
        cardHost.SetValign(Gtk.Align.Center);
        cardHost.SetCanTarget(false);
        cardHost.SetVisible(false);
        Widget.AddOverlay(cardHost);
        Widget.SetClipOverlay(cardHost, false);
    }

    public Gtk.Overlay Widget { get; }

    /// <summary>
    /// Starts a look: the card is made (it may ask the engine first) and shown unless the press has
    /// ended meanwhile. Returns the number to pass to <see cref="Release"/>.
    /// </summary>
    private int Hold(Func<Task<Gtk.Widget?>> makeCard)
    {
        var number = ++holdNumber;
        _ = ShowAsync(number, makeCard);

        return number;
    }

    /// <summary>The press ended: the card folds away.</summary>
    private void Release(int number)
    {
        if (number == 0 || number != holdNumber)
        {
            return;
        }

        // A later hold may not show anything any more.
        holdNumber++;
        Close();
    }

    private async Task ShowAsync(int number, Func<Task<Gtk.Widget?>> makeCard)
    {
        Gtk.Widget? card;

        try
        {
            card = await makeCard();
        }
        catch (Exception)
        {
            // Only a look: when it cannot be made, there is simply nothing to see.
            return;
        }

        if (card is null || number != holdNumber)
        {
            return;
        }

        if (closingTimer != 0)
        {
            GLib.Functions.SourceRemove(closingTimer);
            closingTimer = 0;
        }

        Ui.RemoveAllChildren(cardHost);
        card.AddCssClass("peek-host");
        cardHost.Append(card);
        dim.SetVisible(true);
        cardHost.SetVisible(true);

        if (!usesAnimations)
        {
            dim.AddCssClass("open");
            card.AddCssClass("open");
            return;
        }

        // Opened on the next frame, so the change of class runs as a transition.
        GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () =>
        {
            if (number == holdNumber)
            {
                dim.AddCssClass("open");
                card.AddCssClass("open");
            }

            return false;
        });
    }

    private void Close()
    {
        if (!cardHost.GetVisible())
        {
            return;
        }

        dim.RemoveCssClass("open");
        cardHost.GetFirstChild()?.RemoveCssClass("open");

        if (closingTimer != 0)
        {
            GLib.Functions.SourceRemove(closingTimer);
        }

        // Start the exit immediately. Only detach the shadow caster after its transparent
        // parent and the dimmer have faded. A new hold cancels this cleanup in ShowAsync.
        if (usesAnimations)
        {
            closingTimer = GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, ClosingMilliseconds, Detach);
        }
        else
        {
            Detach();
        }

        bool Detach()
        {
            closingTimer = 0;
            dim.SetVisible(false);
            cardHost.SetVisible(false);
            Ui.RemoveAllChildren(cardHost);

            return false;
        }
    }

    /// <summary>
    /// Lets a widget be held for a look: after a short hold the card shows, and goes when it is let
    /// go. The hold claims the press, so the tile does not open after it.
    /// </summary>
    private void Attach(Gtk.Widget widget, Theme theme, Func<Task<Gtk.Widget?>> makeCard)
    {
        var press = Gtk.GestureLongPress.New();
        // Claim only a recognised hold, before a button or a list row acts on release.
        press.SetPropagationPhase(Gtk.PropagationPhase.Capture);
        // As short as GTK allows (a quarter of a second), near the Mac's 200 ms.
        press.SetDelayFactor(0.5);
        var number = 0;
        press.OnPressed += (_, _) =>
        {
            press.SetState(Gtk.EventSequenceState.Claimed);
            usesAnimations = theme.UsesAnimations && Gtk.Settings.GetDefault()?.GtkEnableAnimations != false;
            number = Hold(makeCard);
        };
        press.OnEnd += (_, _) => Release(number);
        press.OnCancel += (_, _) => Release(number);
        press.OnCancelled += (_, _) => Release(number);
        widget.OnUnmap += (_, _) => Release(number);
        widget.AddController(press);
    }

    /// <summary>Lets a character's tile be held for a look at the character.</summary>
    public void AttachCharacter(Gtk.Widget widget, Func<string> symbol, Akarui.Shared.EngineConnection engine, Theme theme) =>
        Attach(widget, theme, async () =>
        {
            var shown = symbol();

            return shown.Length == 0 ? null : CharacterCard(await engine.SendAsync<CharacterDetail>("character", new { symbol = shown }), theme);
        });

    /// <summary>Lets a deck's row be held for a look at the deck.</summary>
    public void AttachDeck(Gtk.Widget widget, string id, Akarui.Shared.EngineConnection engine, Theme theme) =>
        Attach(widget, theme, async () => DeckCard(await engine.SendAsync<DeckDetail>("deck", new { id }), theme));

    /// <summary>Preview the same dictionary entry in the library and inside a lesson, without another request.</summary>
    public void AttachWord(Gtk.Widget widget, CollectionEntry word, Theme theme) =>
        Attach(widget, theme, () => Task.FromResult<Gtk.Widget?>(WordCard(word, theme)));

    // The cards

    private static Gtk.Widget WordCard(CollectionEntry word, Theme theme)
    {
        var content = Ui.Column(8, Ui.Centered(Ui.Japanese(word.Text, theme, 38)));
        if (word.SeparateReading.Length > 0)
        {
            content.Append(Ui.Centered(Ui.Muted(word.SeparateReading, "body-large")));
        }
        content.Append(Ui.Centered(Ui.Text(word.Meaning, "title-text")));
        return Frame(content, 330);
    }

    /// <summary>The character, its meaning, a line for each kind of reading, and how well it is known.</summary>
    public static Gtk.Widget CharacterCard(CharacterDetail detail, Theme theme)
    {
        var card = detail.Card;
        var symbol = Ui.Centered(Ui.Japanese(card.Symbol, theme, 84));
        var meaning = Ui.Centered(Ui.Text(card.Meaning, "title-3"));
        meaning.SetLines(2);
        meaning.SetEllipsize(Pango.EllipsizeMode.End);
        var column = Ui.Column(10, symbol, meaning);

        var readings = PeekText.Readings(card);

        if (readings.Count > 0)
        {
            var lines = Ui.Column(4);

            foreach (var line in readings)
            {
                var label = Ui.Muted(line.Label, "caption-text");
                label.SetWrap(false);
                var text = Ui.Japanese(line.Text, theme, 15);
                text.SetWrap(false);
                text.SetEllipsize(Pango.EllipsizeMode.End);
                var row = Ui.Row(8, label, text);
                row.SetHalign(Gtk.Align.Center);
                lines.Append(row);
            }

            column.Append(lines);
        }

        column.Append(Ui.Centered(Ui.Muted(PeekText.CharacterSummary(detail), "caption-text")));

        return Frame(column, 300);
    }

    /// <summary>A deck at a glance: its name, what it is about, its kanji and how many are learned.</summary>
    public static Gtk.Widget DeckCard(DeckDetail detail, Theme theme)
    {
        var column = Ui.Column(12, Ui.Centered(Ui.Text(detail.Name, "title-3")));

        if (detail.Description.Length > 0)
        {
            var description = Ui.Centered(Ui.Muted(detail.Description));
            description.SetLines(2);
            description.SetEllipsize(Pango.EllipsizeMode.End);
            column.Append(description);
        }

        if (detail.IsWords)
        {
            var vocabulary = Ui.Column(6);
            foreach (var word in PeekText.WordLines(detail))
            {
                var spelling = Ui.Japanese(word.Spelling, theme, word.Size);
                spelling.SetWrap(false);
                spelling.SetXalign(0);
                spelling.SetSizeRequest(100, -1);
                var meaning = Ui.Muted(word.Translation, "caption-text");
                meaning.SetLines(2);
                meaning.SetEllipsize(Pango.EllipsizeMode.End);
                meaning.SetHexpand(true);
                vocabulary.Append(Ui.Row(12, spelling, meaning));
            }
            column.Append(vocabulary);
        }
        else
        {
            var tiles = Ui.WrappingRow(6, centersLines: true);
            tiles.SetMaxChildrenPerLine(8);
            foreach (var kanji in detail.Kanji.Take(PeekText.ShownKanji))
            {
                var tile = Ui.Japanese(kanji.Symbol, theme, 22);
                tile.SetWrap(false);
                tile.SetSizeRequest(40, 40);
                tile.AddCssClass("peek-tile");
                tile.AddCssClass(kanji.State);
                tiles.Append(tile);
            }
            column.Append(tiles);
        }

        var summary = Ui.Centered(Ui.Muted(PeekText.DeckSummary(detail), "caption-text"));
        summary.AddCssClass("numeric");
        column.Append(summary);

        return Frame(column, 400);
    }

    private static Gtk.Widget Frame(Gtk.Box column, int width)
    {
        column.SetMarginTop(20);
        column.SetMarginBottom(20);
        column.SetMarginStart(20);
        column.SetMarginEnd(20);
        // Reserve the entire blur radius and vertical offset inside the animated layer.
        // A clamp shrinks the content, not those transparent margins, on a narrow window.
        const int shadowSpace = 48;
        var frame = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
        frame.AddCssClass("peek-card");
        frame.SetMarginTop(shadowSpace);
        frame.SetMarginBottom(shadowSpace);
        frame.SetMarginStart(shadowSpace);
        frame.SetMarginEnd(shadowSpace);
        frame.Append(column);

        var clamp = Adw.Clamp.New();
        var maximum = width + 2 * (20 + shadowSpace + 1);
        clamp.SetMaximumSize(maximum);
        clamp.SetTighteningThreshold(maximum);
        clamp.SetChild(frame);
        return clamp;
    }
}
