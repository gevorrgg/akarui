/**
 * Compares ink with reference strokes in KanjiVG's 109×109 space. Shape (does the stroke lie where
 * it should), direction and order are judged separately, so feedback can name what went wrong.
 */
import { average, clamp } from './numbers.ts';
import type { Point } from './strokePath.ts';

const SAMPLE_COUNT = 20;

export interface StrokeComparison {
  isMatch: boolean;
  isReversed: boolean;
  /** Mean distance from the reference, in KanjiVG units. */
  deviation: number;
}

export interface JudgedStroke {
  referenceIndex: number | null;
  isReversed: boolean;
  isOutOfOrder: boolean;
}

export interface DrawingComparison {
  score: number;
  strokes: JudgedStroke[];
  missingCount: number;
  extraCount: number;
  outOfOrderCount: number;
  reversedCount: number;
}

function getDistance(first: Point, second: Point): number {
  return Math.hypot(first.x - second.x, first.y - second.y);
}

function getLength(points: Point[]): number {
  let length = 0;

  for (let index = 1; index < points.length; index++) {
    length += getDistance(points[index - 1], points[index]);
  }

  return length;
}

/** Redistributes points at equal distances along the line. */
export function resample(points: Point[], count: number = SAMPLE_COUNT): Point[] {
  if (points.length < 2) {
    return Array.from({ length: count }, () => points[0]);
  }

  const step = getLength(points) / (count - 1);
  const resampled: Point[] = [points[0]];
  let segmentIndex = 1;
  let distanceBeforeSegment = 0;

  for (let sampleIndex = 1; sampleIndex < count - 1; sampleIndex++) {
    const targetDistance = step * sampleIndex;
    let segmentLength = getDistance(points[segmentIndex - 1], points[segmentIndex]);

    while (distanceBeforeSegment + segmentLength < targetDistance && segmentIndex < points.length - 1) {
      distanceBeforeSegment += segmentLength;
      segmentIndex++;
      segmentLength = getDistance(points[segmentIndex - 1], points[segmentIndex]);
    }

    const start = points[segmentIndex - 1];
    const end = points[segmentIndex];
    const fraction = segmentLength === 0 ? 0 : (targetDistance - distanceBeforeSegment) / segmentLength;

    resampled.push({ x: start.x + (end.x - start.x) * fraction, y: start.y + (end.y - start.y) * fraction });
  }

  resampled.push(points[points.length - 1]);

  return resampled;
}

function getDeviation(stroke: Point[], reference: Point[]): number {
  const distances = stroke.map((point, index) => getDistance(point, reference[index]));
  const endpointDistances = [distances[0], distances[distances.length - 1]];

  return average(distances) * 0.65 + average(endpointDistances) * 0.35;
}

/** 1 when both strokes head the same way, -1 when they head in opposite directions. */
function getHeadingAgreement(stroke: Point[], reference: Point[]): number {
  const strokeEnd = stroke[stroke.length - 1];
  const referenceEnd = reference[reference.length - 1];
  const strokeHeading = { x: strokeEnd.x - stroke[0].x, y: strokeEnd.y - stroke[0].y };
  const referenceHeading = { x: referenceEnd.x - reference[0].x, y: referenceEnd.y - reference[0].y };

  const dotProduct = strokeHeading.x * referenceHeading.x + strokeHeading.y * referenceHeading.y;
  const lengthProduct = Math.hypot(strokeHeading.x, strokeHeading.y) * Math.hypot(referenceHeading.x, referenceHeading.y);

  return dotProduct / (lengthProduct || 1);
}

/** Ink much longer or shorter than the reference is unlikely to be the same stroke. */
function getLengthPenalty(stroke: Point[], reference: Point[]): number {
  const smoothing = 5;
  // On a tiny mark such as the second stroke of ゃ in じゃ, twenty samples mostly
  // measure hand tremor. Measure length more coarsely, but still test the full path and direction.
  const isShortMark = getBounds([stroke]).size <= 12;
  const measuredLength = (points: Point[]) => getLength(isShortMark ? resample(points, 6) : points);
  const lengthRatio = (measuredLength(stroke) + smoothing) / (measuredLength(reference) + smoothing);
  const excess = Math.abs(Math.log(lengthRatio)) - 0.45;

  return 14 * Math.max(0, excess);
}

/** The circle of ぱ: a closed line that people begin anywhere and draw either way round. */
function isSmallCircle(stroke: Point[]): boolean {
  const { size } = getBounds([stroke]);
  const gap = getDistance(stroke[0], stroke[stroke.length - 1]);

  return size < 20 && gap < size * 0.4 && getLength(stroke) > size * 2.5;
}

function compareWithCircle(ink: Point[], circle: Point[], tolerance: number): StrokeComparison {
  const drawn = getBounds([ink]);
  const expected = getBounds([circle]);
  const deviation = getDistance(drawn.center, expected.center);
  const hasSimilarSize = drawn.size < expected.size * 2.5;
  const gap = getDistance(ink[0], ink[ink.length - 1]);
  const isClosed = gap < drawn.size * 0.7;

  return { isMatch: deviation < tolerance && hasSimilarSize && isClosed, isReversed: false, deviation };
}

export function compareStroke(ink: Point[], reference: Point[], tolerance: number): StrokeComparison {
  if (isSmallCircle(reference)) {
    return compareWithCircle(ink, reference, tolerance);
  }

  const stroke = resample(ink);
  const referenceStroke = resample(reference);
  const lengthPenalty = getLengthPenalty(stroke, referenceStroke);

  const forwardDeviation = getDeviation(stroke, referenceStroke) + lengthPenalty;
  const backwardDeviation = getDeviation(stroke.toReversed(), referenceStroke) + lengthPenalty;
  const headingAgreement = getHeadingAgreement(stroke, referenceStroke);

  const isReversed = backwardDeviation < forwardDeviation
    && backwardDeviation < tolerance
    && headingAgreement < -0.2;
  const isMatch = !isReversed
    && forwardDeviation < tolerance
    && headingAgreement > 0.2;

  return { isMatch, isReversed, deviation: isReversed ? backwardDeviation : forwardDeviation };
}

interface Bounds {
  center: Point;
  size: number;
}

function getBounds(strokes: Point[][]): Bounds {
  const points = strokes.flat();
  const horizontal = points.map(point => point.x);
  const vertical = points.map(point => point.y);
  const left = Math.min(...horizontal);
  const right = Math.max(...horizontal);
  const top = Math.min(...vertical);
  const bottom = Math.max(...vertical);
  const smallestSize = 12;

  return {
    center: { x: (left + right) / 2, y: (top + bottom) / 2 },
    size: Math.max(right - left, bottom - top, smallestSize),
  };
}

/** A small drawing in a corner is still the right kanji: move and scale it onto the reference. */
function alignToReference(strokes: Point[][], references: Point[][]): Point[][] {
  const drawn = getBounds(strokes);
  const expected = getBounds(references);
  const scale = clamp(expected.size / drawn.size, 0.5, 2.2);

  return strokes.map(stroke => stroke.map(point => ({
    x: (point.x - drawn.center.x) * scale + expected.center.x,
    y: (point.y - drawn.center.y) * scale + expected.center.y,
  })));
}

/** Judges a finished drawing made without help along the way. */
export function compareDrawing(inkStrokes: Point[][], references: Point[][], tolerance: number): DrawingComparison {
  if (inkStrokes.length === 0) {
    return { score: 0, strokes: [], missingCount: references.length, extraCount: 0, outOfOrderCount: 0, reversedCount: 0 };
  }

  const alignedStrokes = alignToReference(inkStrokes, references);
  const unmatchedReferences = new Set(references.keys());
  let latestReferenceIndex = -1;

  const strokes = alignedStrokes.map((stroke): JudgedStroke => {
    let bestIndex: number | null = null;
    let bestComparison: StrokeComparison | null = null;

    for (const referenceIndex of unmatchedReferences) {
      const comparison = compareStroke(stroke, references[referenceIndex], tolerance);
      const isRecognised = comparison.isMatch || comparison.isReversed;
      const isBetter = bestComparison === null || comparison.deviation < bestComparison.deviation;

      if (isRecognised && isBetter) {
        bestIndex = referenceIndex;
        bestComparison = comparison;
      }
    }

    if (bestIndex === null || bestComparison === null) {
      return { referenceIndex: null, isReversed: false, isOutOfOrder: false };
    }

    unmatchedReferences.delete(bestIndex);
    const isOutOfOrder = bestIndex < latestReferenceIndex;
    latestReferenceIndex = Math.max(latestReferenceIndex, bestIndex);

    return { referenceIndex: bestIndex, isReversed: bestComparison.isReversed, isOutOfOrder };
  });

  const extraCount = strokes.filter(stroke => stroke.referenceIndex === null).length;
  const recognised = strokes.filter(stroke => stroke.referenceIndex !== null);
  const flawed = recognised.filter(stroke => stroke.isReversed || stroke.isOutOfOrder);
  const flawlessCount = recognised.length - flawed.length;
  const credit = flawlessCount + flawed.length * 0.6 - extraCount * 0.5;

  return {
    score: clamp(credit / references.length, 0, 1),
    strokes,
    missingCount: unmatchedReferences.size,
    extraCount,
    outOfOrderCount: strokes.filter(stroke => stroke.isOutOfOrder).length,
    reversedCount: strokes.filter(stroke => stroke.isReversed).length,
  };
}
