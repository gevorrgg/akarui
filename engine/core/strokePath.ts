/** Reads KanjiVG path data into points, without needing a browser. */

export interface Point {
  x: number;
  y: number;
}

const CURVE_STEPS = 12;
const pointsByPath = new Map<string, Point[]>();

function getCurvePoint(start: Point, firstControl: Point, secondControl: Point, end: Point, progress: number): Point {
  const remaining = 1 - progress;
  const startWeight = remaining ** 3;
  const firstWeight = 3 * remaining ** 2 * progress;
  const secondWeight = 3 * remaining * progress ** 2;
  const endWeight = progress ** 3;

  return {
    x: start.x * startWeight + firstControl.x * firstWeight + secondControl.x * secondWeight + end.x * endWeight,
    y: start.y * startWeight + firstControl.y * firstWeight + secondControl.y * secondWeight + end.y * endWeight,
  };
}

function parsePath(path: string): Point[] {
  const points: Point[] = [];
  let position: Point = { x: 0, y: 0 };
  let previousControl: Point | null = null;

  function readPoint(numbers: number[], index: number, isRelative: boolean): Point {
    const origin = isRelative ? position : { x: 0, y: 0 };

    return { x: origin.x + numbers[index], y: origin.y + numbers[index + 1] };
  }

  function drawCurve(firstControl: Point, secondControl: Point, end: Point) {
    for (let step = 1; step <= CURVE_STEPS; step++) {
      points.push(getCurvePoint(position, firstControl, secondControl, end, step / CURVE_STEPS));
    }

    previousControl = secondControl;
    position = end;
  }

  for (const [, command, argumentText] of path.matchAll(/([A-Za-z])([^A-Za-z]*)/g)) {
    const numbers = (argumentText.match(/-?\d*\.?\d+/g) ?? []).map(Number);
    const isRelative = command === command.toLowerCase();

    switch (command.toLowerCase()) {
      case 'm':
      case 'l': {
        for (let index = 0; index < numbers.length; index += 2) {
          position = readPoint(numbers, index, isRelative);
          points.push(position);
        }

        previousControl = null;
        break;
      }

      case 'c': {
        for (let index = 0; index < numbers.length; index += 6) {
          const firstControl = readPoint(numbers, index, isRelative);
          const secondControl = readPoint(numbers, index + 2, isRelative);
          const end = readPoint(numbers, index + 4, isRelative);
          drawCurve(firstControl, secondControl, end);
        }

        break;
      }

      case 's': {
        for (let index = 0; index < numbers.length; index += 4) {
          const reflectedFrom: Point = previousControl ?? position;
          const firstControl = { x: 2 * position.x - reflectedFrom.x, y: 2 * position.y - reflectedFrom.y };
          const secondControl = readPoint(numbers, index, isRelative);
          const end = readPoint(numbers, index + 2, isRelative);
          drawCurve(firstControl, secondControl, end);
        }

        break;
      }

      default:
        throw new Error(`Unsupported path command "${command}" in ${path}`);
    }
  }

  return points;
}

export function getPathPoints(path: string): Point[] {
  const known = pointsByPath.get(path);

  if (known) {
    return known;
  }

  const points = parsePath(path);
  pointsByPath.set(path, points);

  return points;
}
