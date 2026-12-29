using Akarui.Shared.Reading;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views.Reading;

/// <summary>
/// One paragraph of a text, laid out as on the Mac: its words flow from line to line, each part under a
/// reading has the reading above it, and every line keeps the room for readings so that lines stay
/// evenly spaced. A word is never parted at a line end, and punctuation stays with the word before it
/// (Japanese line-breaking rules). Clicking a word chooses it.
/// </summary>
public sealed class FuriganaParagraph
{
    /// <summary>Characters a line may not start with: closing marks, small kana and the long vowel mark.</summary>
    private const string NoLineStart = "、。，．・：；？！」』）】〉》〕］｝ー…‥々ゝゞぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮヵヶ";

    /// <summary>Characters a line may not end with: opening marks.</summary>
    private const string NoLineEnd = "「『（【〈《〔［｛";

    /// <summary>A word longer than this without readings may be parted, so that it never runs past the line.</summary>
    private const int LongestUnbrokenRun = 14;

    private readonly ReadingParagraph paragraph;
    private readonly Theme theme;
    private readonly double size;
    private readonly bool showsReadings;
    private readonly Dictionary<int, Border> pieceBorders = [];
    private ReadingRange? highlight;

    public FuriganaParagraph(ReadingParagraph paragraph, Theme theme, double size, FuriganaMode mode, ReaderProfile profile)
    {
        this.paragraph = paragraph;
        this.theme = theme;
        this.size = paragraph.IsHeading ? size * 1.25 : size;
        showsReadings = mode != FuriganaMode.None;

        var panel = new WrapPanel { Spacing = 0, LineSpacing = Math.Round(this.size * 0.25) };

        foreach (var group in UnbreakableGroups(paragraph.Pieces))
        {
            var groupRow = new StackPanel { Orientation = Orientation.Horizontal };

            foreach (var index in group)
            {
                groupRow.Children.Add(CreatePiece(index, mode.Shown(paragraph.Pieces[index], profile)));
            }

            panel.Children.Add(groupRow.Children.Count == 1 ? Detach(groupRow) : groupRow);
        }

        Element = panel;
    }

    public FrameworkElement Element { get; }

    /// <summary>Raised when the learner clicks a word that has something to show.</summary>
    public event Action<ReadingPiece, bool>? PieceChosen;

    private double RubySize => Math.Round(size * 0.5);

    /// <summary>The room above each line for its readings; without furigana, none.</summary>
    private double RubyRoom => showsReadings ? Math.Ceiling(RubySize * 1.3) : 0;

    private static UIElement Detach(StackPanel row)
    {
        var only = row.Children[0];
        row.Children.Clear();

        return only;
    }

    /// <summary>Highlight every piece touched by the original body range, even over a line break.</summary>
    public void ShowSelection(ReadingRange? range)
    {
        if (paragraph.Pieces.Count == 0) return;
        var paragraphRange = paragraph.Pieces[0].Range.Through(paragraph.Pieces[^1].Range);
        var next = range?.Overlaps(paragraphRange) == true ? range : null;
        if (highlight == next) return;

        foreach (var (index, border) in pieceBorders)
        {
            var piece = paragraph.Pieces[index].Range;
            var selected = next?.Overlaps(piece) == true;
            if (selected != (highlight?.Overlaps(piece) == true))
            {
                border.Background = new SolidColorBrush(selected ? theme.AccentSoft : Microsoft.UI.Colors.Transparent);
            }
        }
        highlight = next;
    }

    /// <summary>
    /// The pieces in runs that stay on one line together: a piece starting with a closing mark joins the
    /// one before it, and a piece ending with an opening mark joins the one after it.
    /// </summary>
    private static List<List<int>> UnbreakableGroups(IReadOnlyList<ReadingPiece> pieces)
    {
        var groups = new List<List<int>>();

        for (var index = 0; index < pieces.Count; index++)
        {
            var text = pieces[index].Text;
            var joinsPrevious = groups.Count > 0 && text.Length > 0 && NoLineStart.Contains(text[0]);
            var previousText = index > 0 ? pieces[index - 1].Text : "";
            var previousOpens = previousText.Length > 0 && NoLineEnd.Contains(previousText[^1]);

            if ((joinsPrevious || previousOpens) && groups.Count > 0)
            {
                groups[^1].Add(index);
            }
            else
            {
                groups.Add([index]);
            }
        }

        return groups;
    }

    /// <summary>One word: its parts, each with its reading above it (or the empty room for one).</summary>
    private FrameworkElement CreatePiece(int index, IReadOnlyList<Ruby> shownRubies)
    {
        var piece = paragraph.Pieces[index];
        var parts = new StackPanel { Orientation = Orientation.Horizontal };
        var position = 0;

        foreach (var ruby in shownRubies.OrderBy(ruby => ruby.Offset))
        {
            var start = Math.Clamp(ruby.Offset, position, piece.Text.Length);
            var end = Math.Clamp(ruby.Offset + ruby.Length, start, piece.Text.Length);

            if (end <= start)
            {
                continue;
            }

            AddPlainParts(parts, piece.Text[position..start]);
            parts.Children.Add(CreatePart(piece.Text[start..end], ruby.Reading));
            position = end;
        }

        AddPlainParts(parts, piece.Text[position..]);

        var border = new Border
        {
            Child = parts,
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };

        pieceBorders[index] = border;
        if (piece.IsWord)
        {
            var readings = string.Concat(piece.Ruby.Select(ruby => ruby.Reading));
            AutomationProperties.SetName(border, readings.Length > 0 ? $"{piece.Text}, {readings}" : piece.Text);
            border.Tapped += (_, args) =>
            {
                args.Handled = true;
                PieceChosen?.Invoke(piece, false);
            };
            border.RightTapped += (_, args) =>
            {
                args.Handled = true;
                PieceChosen?.Invoke(piece, true);
            };
        }

        return border;
    }

    /// <summary>Text without readings; a long run is parted into a few characters each, so that it can wrap.</summary>
    private void AddPlainParts(StackPanel parts, string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        if (text.Length <= LongestUnbrokenRun)
        {
            parts.Children.Add(CreatePart(text, null));

            return;
        }

        foreach (var chunk in text.Chunk(4))
        {
            parts.Children.Add(CreatePart(new string(chunk), null));
        }
    }

    private FrameworkElement CreatePart(string text, string? reading)
    {
        var baseText = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontFamily = theme.CharacterFont,
            FontWeight = paragraph.IsHeading ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = new SolidColorBrush(theme.Ink),
            Language = "ja",
            IsTextScaleFactorEnabled = false,
            TextWrapping = TextWrapping.NoWrap,
            HorizontalAlignment = HorizontalAlignment.Center,
        };

        if (!showsReadings)
        {
            return baseText;
        }

        var rubyText = new TextBlock
        {
            Text = reading ?? "",
            FontSize = RubySize,
            FontFamily = theme.CharacterFont,
            Foreground = new SolidColorBrush(theme.Muted),
            Language = "ja",
            IsTextScaleFactorEnabled = false,
            TextWrapping = TextWrapping.NoWrap,
            HorizontalAlignment = HorizontalAlignment.Center,
            Height = RubyRoom,
            // The reading is part of the word's name for screen readers, not read again on its own.
            IsHitTestVisible = false,
        };

        AutomationProperties.SetAccessibilityView(rubyText, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);

        return new StackPanel { Children = { rubyText, baseText } };
    }
}
