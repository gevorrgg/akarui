/** Finds a clear spot beside the start of each stroke for its number. */
import { resample } from './strokeMatching.ts';
import { getPathPoints, type Point } from './strokePath.ts';

const DIRECTION_COUNT = 16;
const DISTANCES_FROM_START = [7, 9.5];
const DRAWING_SIZE = 109;
const MARGIN = 4;
/** A number may lie near a stroke, but not near another number. */
const STROKE_CLEARANCE = 5.5;
const NUMBER_CLEARANCE = 8;

function getDistance(first: Point, second: Point): number {
  return Math.hypot(first.x - second.x, first.y - second.y);
}

function getDistanceToNearest(position: Point, points: Point[]): number {
  const distances = points.map(point => getDistance(position, point));

  return Math.min(...distances);
}

function isInsideDrawing({ x, y }: Point): boolean {
  const isInsideAcross = x >= MARGIN && x <= DRAWING_SIZE - MARGIN;
  const isInsideDown = y >= MARGIN && y <= DRAWING_SIZE - MARGIN;

  return isInsideAcross && isInsideDown;
}

function listPositionsAround(start: Point): Point[] {
  const positions = DISTANCES_FROM_START.flatMap(distance => {
    return Array.from({ length: DIRECTION_COUNT }, (_, index) => {
      const angle = (index / DIRECTION_COUNT) * 2 * Math.PI;

      return { x: start.x + Math.cos(angle) * distance, y: start.y + Math.sin(angle) * distance };
    });
  });

  return positions.filter(isInsideDrawing);
}

/** 1 means entirely clear; closer neighbours lower it. */
function getClearance(position: Point, strokePoints: Point[], placedNumbers: Point[]): number {
  const strokeClearance = getDistanceToNearest(position, strokePoints) / STROKE_CLEARANCE;
  const numberClearance = getDistanceToNearest(position, placedNumbers) / NUMBER_CLEARANCE;

  return Math.min(1, strokeClearance, numberClearance);
}

export function placeStrokeNumbers(paths: string[]): Point[] {
  const strokes = paths.map(getPathPoints);
  const strokePoints = strokes.flatMap(points => resample(points));
  const placedNumbers: Point[] = [];

  for (const [start] of strokes) {
    let clearestPosition = start;
    let highestClearance = 0;

    for (const position of listPositionsAround(start)) {
      const clearance = getClearance(position, strokePoints, placedNumbers);

      if (clearance > highestClearance) {
        clearestPosition = position;
        highestClearance = clearance;
      }
    }

    placedNumbers.push(clearestPosition);
  }

  return placedNumbers;
}
