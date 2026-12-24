using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>Distances between a point and the strokes of a character, in KanjiVG's 109 by 109 box.</summary>
public static class StrokeGeometry
{
    /// <summary>
    /// The stroke that passes closest to the point, as when the learner taps a stroke.
    /// </summary>
    /// <param name="point">The tapped point.</param>
    /// <param name="strokes">Each stroke as the points along it.</param>
    /// <param name="farthest">How far from a stroke the point may be and still count.</param>
    /// <returns>The stroke's place in the stroke order, or null when none passes close enough.</returns>
    public static int? NearestStroke(StrokePoint point, IReadOnlyList<IReadOnlyList<StrokePoint>> strokes, double farthest)
    {
        int? nearestIndex = null;
        var nearestDistance = farthest;

        for (var strokeIndex = 0; strokeIndex < strokes.Count; strokeIndex++)
        {
            var distance = DistanceToStroke(point, strokes[strokeIndex]);

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestIndex = strokeIndex;
            }
        }

        return nearestIndex;
    }

    /// <summary>The shortest distance from the point to any part of the stroke.</summary>
    public static double DistanceToStroke(StrokePoint point, IReadOnlyList<StrokePoint> strokePoints)
    {
        var shortest = double.MaxValue;

        for (var index = 1; index < strokePoints.Count; index++)
        {
            var distance = DistanceToSegment(point, strokePoints[index - 1], strokePoints[index]);
            shortest = Math.Min(shortest, distance);
        }

        return shortest;
    }

    /// <summary>
    /// The distance from the point to the closest point of the straight line between start and end.
    /// That closest point is found as a share of the way along the line, kept between its two ends.
    /// </summary>
    private static double DistanceToSegment(StrokePoint point, StrokePoint start, StrokePoint end)
    {
        var segmentX = end.X - start.X;
        var segmentY = end.Y - start.Y;
        var segmentLengthSquared = (segmentX * segmentX) + (segmentY * segmentY);
        var isPoint = segmentLengthSquared == 0;
        var share = isPoint ? 0 : (((point.X - start.X) * segmentX) + ((point.Y - start.Y) * segmentY)) / segmentLengthSquared;
        var shareWithinSegment = Math.Clamp(share, 0, 1);
        var closestX = start.X + (shareWithinSegment * segmentX);
        var closestY = start.Y + (shareWithinSegment * segmentY);

        return Math.Sqrt(Math.Pow(point.X - closestX, 2) + Math.Pow(point.Y - closestY, 2));
    }
}
