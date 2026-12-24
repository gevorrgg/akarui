using System.Text;
using Akarui.Linux.Services;
using Akarui.Shared.Reading;

namespace Akarui.Linux.Views.Reading;

/// <summary>Which furigana the reader shows: all, only over kanji the learner has not made strong, or none.</summary>
public enum FuriganaMode
{
    All,
    NewKanji,
    None,
}

public static class FuriganaModes
{
    public static string Raw(this FuriganaMode mode) => mode switch
    {
        FuriganaMode.All => "all",
        FuriganaMode.None => "none",
        _ => "newKanji",
    };

    public static string Label(this FuriganaMode mode) => mode switch
    {
        FuriganaMode.All => "All",
        FuriganaMode.None => "None",
        _ => "New Kanji",
    };

    public static FuriganaMode FromRaw(string? raw) => raw switch
    {
        "all" => FuriganaMode.All,
        "none" => FuriganaMode.None,
        _ => FuriganaMode.NewKanji,
    };

    /// <summary>The readings of a piece this mode shows.</summary>
    public static IReadOnlyList<Ruby> Shown(this FuriganaMode mode, ReadingPiece piece, ReaderProfile profile) => mode switch
    {
        FuriganaMode.None => [],
        FuriganaMode.All => piece.Ruby,
        _ => piece.Ruby.Where(ruby =>
        {
            var end = Math.Min(piece.Text.Length, ruby.Offset + ruby.Length);

            return ruby.Offset < end && ReaderProfile.KanjiIn(piece.Text[ruby.Offset..end]).Any(symbol => !profile.IsStrong(symbol));
        }).ToList(),
    };
}

/// <summary>
/// One paragraph of a text, drawn as text is: Pango lays out the words and breaks the lines (with
/// Japanese line-breaking rules), and each reading is drawn over its kanji in the room left above every
/// line. A word under a reading never breaks across lines. Clicking a word chooses it.
/// </summary>
public sealed class FuriganaParagraph
{
    /// <summary>Joins the characters under one reading so that a line never breaks inside them.</summary>
    private const string WordJoiner = "\u2060";

    private readonly ReadingParagraph paragraph;
    private readonly Theme theme;
    private readonly double size;
    private readonly bool showsReadings;
    private readonly IReadOnlyList<(int Start, int End, int Piece)> pieceRanges;
    private readonly IReadOnlyList<(int Start, int End, string Reading, bool IsFromSource)> rubyRanges;
    private readonly string text;
    private readonly byte[] textBytes;
    private Pango.Layout? layout;
    private int laidOutWidth = -1;
    private int chosenPiece = -1;

    public FuriganaParagraph(ReadingParagraph paragraph, Theme theme, double size, FuriganaMode mode, ReaderProfile profile)
    {
        this.paragraph = paragraph;
        this.theme = theme;
        this.size = paragraph.IsHeading ? size * 1.25 : size;
        showsReadings = mode != FuriganaMode.None;

        var builder = new StringBuilder();
        var bytes = 0;
        var pieces = new List<(int, int, int)>();
        var rubies = new List<(int, int, string, bool)>();

        void Append(string part)
        {
            builder.Append(part);
            bytes += Encoding.UTF8.GetByteCount(part);
        }

        for (var index = 0; index < paragraph.Pieces.Count; index++)
        {
            var piece = paragraph.Pieces[index];
            var pieceStart = bytes;
            var position = 0;

            foreach (var ruby in mode.Shown(piece, profile).OrderBy(ruby => ruby.Offset))
            {
                var start = Math.Clamp(ruby.Offset, position, piece.Text.Length);
                var end = Math.Clamp(ruby.Offset + ruby.Length, start, piece.Text.Length);

                if (end <= start)
                {
                    continue;
                }

                Append(piece.Text[position..start]);
                var rubyStart = bytes;
                Append(string.Join(WordJoiner, piece.Text[start..end].EnumerateRunes().Select(rune => rune.ToString())));
                rubies.Add((rubyStart, bytes, ruby.Reading, ruby.IsFromSource));
                position = end;
            }

            Append(piece.Text[position..]);
            pieces.Add((pieceStart, bytes, index));
        }

        text = builder.ToString();
        textBytes = Encoding.UTF8.GetBytes(text);
        pieceRanges = pieces;
        rubyRanges = rubies;
        HasReadings = rubies.Count > 0;

        Area.SetHexpand(true);
        Area.SetContentHeight((int)Math.Ceiling(LineHeight));
        Area.SetDrawFunc((_, context, width, _) => Draw(context, width));
        Area.OnResize += (_, args) => LayOut(args.Width);

        var click = Gtk.GestureClick.New();
        click.OnReleased += (_, args) => OnClicked(args.X, args.Y);
        Area.AddController(click);

        var motion = Gtk.EventControllerMotion.New();
        motion.OnMotion += (_, args) => Area.SetCursorFromName(PieceAt(args.X, args.Y) is int piece && IsChoosable(paragraph.Pieces[piece]) ? "pointer" : null);
        Area.AddController(motion);
    }

    public Gtk.DrawingArea Area { get; } = Gtk.DrawingArea.New();

    public ReadingParagraph Paragraph => paragraph;

    /// <summary>Raised when the learner clicks a word that has something to show.</summary>
    public event Action<ReadingPiece>? PieceChosen;

    private bool HasReadings { get; }

    private double RubySize => Math.Round(size * 0.5);

    /// <summary>
    /// The room above each line for its readings, even in lines without any, so that lines stay evenly
    /// spaced; without furigana, an ordinary gap between lines.
    /// </summary>
    private double RubyRoom => showsReadings ? Math.Ceiling(RubySize * 1.25) : Math.Ceiling(size * 0.35);

    private double LineHeight => size * 1.5 + RubyRoom;

    private static bool IsChoosable(ReadingPiece piece) => piece.VocabularyId is not null || piece.Kanji.Count > 0;

    public void ShowChosen(ReadingPiece? piece)
    {
        chosenPiece = piece is null ? -1 : paragraph.Pieces.ToList().FindIndex(other => other.Id == piece.Id);
        Area.QueueDraw();
    }

    private Pango.FontDescription Font(double pixels, bool isBold = false)
    {
        var description = Pango.FontDescription.FromString(Controls.Ui.FontDescription(theme.CharacterFamily, pixels));

        if (isBold)
        {
            description.SetWeight(Pango.Weight.Semibold);
        }

        return description;
    }

    private void LayOut(int width)
    {
        if (width <= 0 || (width == laidOutWidth && layout is not null))
        {
            return;
        }

        laidOutWidth = width;
        layout = Area.CreatePangoLayout(text);
        layout.SetFontDescription(Font(size, paragraph.IsHeading));
        layout.SetWidth(width * Pango.Constants.SCALE);
        layout.SetWrap(Pango.WrapMode.WordChar);
        layout.SetSpacing((int)(RubyRoom * Pango.Constants.SCALE));
        layout.GetPixelSize(out _, out var height);
        var wantedHeight = (int)Math.Ceiling(height + RubyRoom + size * 0.15);

        // GTK ignores a new size asked for while it is handing out sizes, so it is asked for just after.
        if (wantedHeight != Area.GetContentHeight())
        {
            GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_HIGH_IDLE, () =>
            {
                Area.SetContentHeight(wantedHeight);

                return false;
            });
        }
    }

    private void Draw(Cairo.Context context, int width)
    {
        LayOut(width);

        if (layout is null)
        {
            return;
        }

        Area.GetColor(out var ink);

        if (chosenPiece >= 0 && chosenPiece < pieceRanges.Count)
        {
            var (start, end, _) = pieceRanges[chosenPiece];
            context.SetSourceRgba(theme.Accent.Red, theme.Accent.Green, theme.Accent.Blue, 0.18);

            foreach (var box in Boxes(start, end))
            {
                RoundedRectangle(context, box.X - 2, box.Y + RubyRoom - 1, box.Width + 4, box.Height + 2, 4);
                context.Fill();
            }
        }

        context.SetSourceRgba(ink.Red, ink.Green, ink.Blue, ink.Alpha);
        context.MoveTo(0, RubyRoom);
        PangoCairo.Functions.ShowLayout(context, layout);

        if (rubyRanges.Count == 0)
        {
            return;
        }

        var rubyLayout = Area.CreatePangoLayout(null);
        rubyLayout.SetFontDescription(Font(RubySize));

        foreach (var (start, end, reading, _) in rubyRanges)
        {
            var boxes = Boxes(start, end);

            if (boxes.Count == 0)
            {
                continue;
            }

            var box = boxes[0];
            rubyLayout.SetText(reading, -1);
            rubyLayout.GetPixelSize(out var rubyWidth, out var rubyHeight);

            // Centred over its kanji; a reading wider than them spreads evenly over both sides.
            var left = Math.Clamp(box.X + (box.Width - rubyWidth) / 2, 0, Math.Max(0, width - rubyWidth));
            var top = box.Y + RubyRoom - rubyHeight + 1;
            context.SetSourceRgba(theme.Muted.Red, theme.Muted.Green, theme.Muted.Blue, 1);
            context.MoveTo(left, top);
            PangoCairo.Functions.ShowLayout(context, rubyLayout);
        }
    }

    /// <summary>The rectangles, one per line, that a range of the text covers, in pixels.</summary>
    private List<(double X, double Y, double Width, double Height)> Boxes(int start, int end)
    {
        var lines = new Dictionary<int, (double Left, double Right, double Top, double Height)>();
        var index = start;
        var bytes = textBytes;

        while (index < end && index < bytes.Length)
        {
            layout!.IndexToPos(index, out var position);
            var x = position.X / (double)Pango.Constants.SCALE;
            var y = position.Y / (double)Pango.Constants.SCALE;
            var characterWidth = Math.Abs(position.Width / (double)Pango.Constants.SCALE);
            var height = position.Height / (double)Pango.Constants.SCALE;
            var key = (int)Math.Round(y);

            if (characterWidth > 0)
            {
                lines[key] = lines.TryGetValue(key, out var line)
                    ? (Math.Min(line.Left, x), Math.Max(line.Right, x + characterWidth), y, height)
                    : (x, x + characterWidth, y, height);
            }

            index += Utf8Length(bytes[index]);
        }

        return lines.Values.OrderBy(line => line.Top).Select(line => (line.Left, line.Top, line.Right - line.Left, line.Height)).ToList();
    }

    private static int Utf8Length(byte first) => first switch
    {
        < 0x80 => 1,
        < 0xE0 => 2,
        < 0xF0 => 3,
        _ => 4,
    };

    private int? PieceAt(double x, double y)
    {
        if (layout is null)
        {
            return null;
        }

        var isInside = layout.XyToIndex((int)(x * Pango.Constants.SCALE), (int)((y - RubyRoom) * Pango.Constants.SCALE), out var index, out _);

        if (!isInside)
        {
            return null;
        }

        foreach (var (start, end, piece) in pieceRanges)
        {
            if (index >= start && index < end)
            {
                return piece;
            }
        }

        return null;
    }

    private void OnClicked(double x, double y)
    {
        if (PieceAt(x, y) is int index && IsChoosable(paragraph.Pieces[index]))
        {
            PieceChosen?.Invoke(paragraph.Pieces[index]);
        }
    }

    private static void RoundedRectangle(Cairo.Context context, double x, double y, double width, double height, double radius)
    {
        context.NewSubPath();
        context.Arc(x + width - radius, y + radius, radius, -Math.PI / 2, 0);
        context.Arc(x + width - radius, y + height - radius, radius, 0, Math.PI / 2);
        context.Arc(x + radius, y + height - radius, radius, Math.PI / 2, Math.PI);
        context.Arc(x + radius, y + radius, radius, Math.PI, 3 * Math.PI / 2);
        context.ClosePath();
    }
}
