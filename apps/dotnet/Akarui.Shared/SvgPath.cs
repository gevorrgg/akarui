using System.Globalization;

namespace Akarui.Shared;

public enum PathCommandKind
{
    MoveTo,
    LineTo,
    CurveTo,
    Close,
}

/// <summary>One drawing step in absolute coordinates. Only CurveTo uses the two control points.</summary>
public readonly record struct PathCommand(PathCommandKind Kind, double X, double Y, double X1 = 0, double Y1 = 0, double X2 = 0, double Y2 = 0);

/// <summary>
/// Reads the SVG path data of KanjiVG strokes ("M31.5,22.5c0.1,1.6…") into absolute moves, lines
/// and cubic curves, for drawing toolkits that have no SVG path parser of their own (Cairo).
/// </summary>
public static class SvgPath
{
    public static List<PathCommand> Parse(string pathData)
    {
        var reader = new PathReader(pathData);
        var commands = new List<PathCommand>();
        var current = (X: 0.0, Y: 0.0);
        var subpathStart = (X: 0.0, Y: 0.0);
        var lastControl = (X: 0.0, Y: 0.0);
        var lastWasCurve = false;
        var letter = ' ';

        while (reader.HasMore)
        {
            if (reader.NextIsLetter)
            {
                letter = reader.ReadLetter();
            }

            var isRelative = char.IsLower(letter);
            var origin = isRelative ? current : (X: 0.0, Y: 0.0);

            switch (char.ToUpperInvariant(letter))
            {
                case 'M':
                    current = (origin.X + reader.ReadNumber(), origin.Y + reader.ReadNumber());
                    subpathStart = current;
                    commands.Add(new PathCommand(PathCommandKind.MoveTo, current.X, current.Y));
                    // Further pairs after a move are lines.
                    letter = isRelative ? 'l' : 'L';
                    lastWasCurve = false;
                    break;

                case 'L':
                    current = (origin.X + reader.ReadNumber(), origin.Y + reader.ReadNumber());
                    commands.Add(new PathCommand(PathCommandKind.LineTo, current.X, current.Y));
                    lastWasCurve = false;
                    break;

                case 'H':
                    current = (origin.X + reader.ReadNumber(), current.Y);
                    commands.Add(new PathCommand(PathCommandKind.LineTo, current.X, current.Y));
                    lastWasCurve = false;
                    break;

                case 'V':
                    current = (current.X, origin.Y + reader.ReadNumber());
                    commands.Add(new PathCommand(PathCommandKind.LineTo, current.X, current.Y));
                    lastWasCurve = false;
                    break;

                case 'C':
                {
                    var firstControl = (X: origin.X + reader.ReadNumber(), Y: origin.Y + reader.ReadNumber());
                    var secondControl = (X: origin.X + reader.ReadNumber(), Y: origin.Y + reader.ReadNumber());
                    var end = (X: origin.X + reader.ReadNumber(), Y: origin.Y + reader.ReadNumber());
                    commands.Add(new PathCommand(PathCommandKind.CurveTo, end.X, end.Y, firstControl.X, firstControl.Y, secondControl.X, secondControl.Y));
                    current = end;
                    lastControl = secondControl;
                    lastWasCurve = true;
                    break;
                }

                case 'S':
                {
                    // The first control point mirrors the previous curve's second one.
                    var firstControl = lastWasCurve
                        ? (X: 2 * current.X - lastControl.X, Y: 2 * current.Y - lastControl.Y)
                        : current;
                    var secondControl = (X: origin.X + reader.ReadNumber(), Y: origin.Y + reader.ReadNumber());
                    var end = (X: origin.X + reader.ReadNumber(), Y: origin.Y + reader.ReadNumber());
                    commands.Add(new PathCommand(PathCommandKind.CurveTo, end.X, end.Y, firstControl.X, firstControl.Y, secondControl.X, secondControl.Y));
                    current = end;
                    lastControl = secondControl;
                    lastWasCurve = true;
                    break;
                }

                case 'Z':
                    commands.Add(new PathCommand(PathCommandKind.Close, subpathStart.X, subpathStart.Y));
                    current = subpathStart;
                    lastWasCurve = false;
                    break;

                default:
                    throw new FormatException($"The path command '{letter}' is not supported: {pathData}");
            }
        }

        return commands;
    }

    /// <summary>Walks through path text one letter or number at a time.</summary>
    private sealed class PathReader(string text)
    {
        private int position;

        public bool HasMore
        {
            get
            {
                SkipSeparators();

                return position < text.Length;
            }
        }

        public bool NextIsLetter
        {
            get
            {
                SkipSeparators();
                var character = text[position];
                var isExponent = character is 'e' or 'E';

                return char.IsLetter(character) && !isExponent;
            }
        }

        public char ReadLetter()
        {
            SkipSeparators();
            var letter = text[position];
            position++;

            return letter;
        }

        public double ReadNumber()
        {
            SkipSeparators();
            var start = position;
            var hasDot = false;

            if (position < text.Length && text[position] is '-' or '+')
            {
                position++;
            }

            while (position < text.Length)
            {
                var character = text[position];
                var isDigit = char.IsAsciiDigit(character);
                var isFirstDot = character == '.' && !hasDot;
                var isExponent = character is 'e' or 'E';

                if (isExponent)
                {
                    position++;
                    var hasExponentSign = position < text.Length && text[position] is '-' or '+';

                    if (hasExponentSign)
                    {
                        position++;
                    }

                    continue;
                }

                if (!isDigit && !isFirstDot)
                {
                    break;
                }

                hasDot = hasDot || character == '.';
                position++;
            }

            var number = text[start..position];

            return double.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private void SkipSeparators()
        {
            while (position < text.Length && (char.IsWhiteSpace(text[position]) || text[position] == ','))
            {
                position++;
            }
        }
    }
}
