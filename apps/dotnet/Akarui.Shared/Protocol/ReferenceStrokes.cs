namespace Akarui.Shared.Protocol;

/// <summary>How a stroke of the reference character is shown on the drawing pad.</summary>
public enum ReferenceStrokeLook
{
    /// <summary>Not asked for in this exercise: shown in a quiet colour from the start.</summary>
    Given,

    /// <summary>Already written by the learner and accepted.</summary>
    Drawn,

    /// <summary>Shown faintly once the drawing is over, so the learner can compare.</summary>
    Revealed,

    /// <summary>A faint guide to trace over.</summary>
    Traced,

    /// <summary>Not shown yet: the learner writes it from memory.</summary>
    Hidden,
}

/// <summary>
/// The rules of the drawing pad that do not depend on the platform: how each stroke of the
/// reference character is shown as the learner writes, and which stroke comes next.
/// </summary>
public static class ReferenceStrokes
{
    /// <summary>
    /// How one stroke of the reference character is shown now.
    /// </summary>
    /// <param name="drawing">The drawing exercise as the engine described it.</param>
    /// <param name="strokeIndex">The stroke's place in the character's stroke order.</param>
    /// <param name="drawnCount">How many asked-for strokes the learner has written so far (guided drawing).</param>
    /// <param name="isLocked">True when the pad no longer takes strokes, as after another kind of answer.</param>
    /// <param name="isFinished">True when the drawing is done.</param>
    public static ReferenceStrokeLook LookOf(DrawingState drawing, int strokeIndex, int drawnCount, bool isLocked, bool isFinished)
    {
        var positionAmongAsked = PositionOf(drawing.StrokesToDraw, strokeIndex);
        var isGiven = positionAmongAsked < 0;
        var isDrawn = !drawing.IsFreehand && positionAmongAsked < drawnCount;
        var isRevealed = isLocked || (drawing.IsFreehand && isFinished);

        if (isGiven)
        {
            return ReferenceStrokeLook.Given;
        }

        if (isDrawn)
        {
            return ReferenceStrokeLook.Drawn;
        }

        if (isRevealed)
        {
            return ReferenceStrokeLook.Revealed;
        }

        if (drawing.IsTraced)
        {
            return ReferenceStrokeLook.Traced;
        }

        return ReferenceStrokeLook.Hidden;
    }

    /// <summary>
    /// The stroke the learner is to write next, whose direction the pad may show. In freehand
    /// drawing the last stroke stays the answer once every stroke has been written.
    /// </summary>
    /// <param name="drawing">The drawing exercise as the engine described it.</param>
    /// <param name="drawnCount">How many strokes the engine accepted so far (guided drawing).</param>
    /// <param name="freehandStrokeCount">How many strokes the learner wrote so far (freehand drawing).</param>
    /// <returns>The stroke's place in the stroke order, or null when every stroke is written.</returns>
    public static int? NextStrokeToDraw(DrawingState drawing, int drawnCount, int freehandStrokeCount)
    {
        var positionAmongAsked = drawing.IsFreehand
            ? Math.Min(freehandStrokeCount, drawing.StrokesToDraw.Count - 1)
            : drawnCount;
        var isPastTheEnd = positionAmongAsked >= drawing.StrokesToDraw.Count;

        if (isPastTheEnd)
        {
            return null;
        }

        return drawing.StrokesToDraw[positionAmongAsked];
    }

    /// <summary>Where the stroke is among those asked for, or -1 when it is not asked for.</summary>
    private static int PositionOf(IReadOnlyList<int> askedStrokes, int strokeIndex)
    {
        for (var position = 0; position < askedStrokes.Count; position++)
        {
            if (askedStrokes[position] == strokeIndex)
            {
                return position;
            }
        }

        return -1;
    }
}
