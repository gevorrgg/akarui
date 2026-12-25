/** The shapes the pictures of kanji are drawn with, in the 109 by 109 box of the strokes. */
import type { PictureShape } from '../../engine/content/types.ts';

export type Position = [x: number, y: number];

/** How far the control points of a Bézier curve lie from its ends to make a quarter of a circle. */
const CIRCLE_CURVE = 0.5523;

export const area = (path: string): PictureShape => ({ path, isFilled: true });
export const line = (path: string): PictureShape => ({ path, isFilled: false });

export function areaBetween(...corners: Position[]): PictureShape {
  return area(`M${corners.map(([x, y]) => `${x} ${y}`).join('L')}Z`);
}

export function rectangle(left: number, top: number, right: number, bottom: number): PictureShape {
  return areaBetween([left, top], [right, top], [right, bottom], [left, bottom]);
}

function drawEllipse(x: number, y: number, width: number, height: number): string {
  const round = (value: number) => Math.round(value * 10) / 10;
  const curve = (...numbers: number[]) => `C${numbers.map(round).join(' ')}`;
  const [across, down] = [width * CIRCLE_CURVE, height * CIRCLE_CURVE];

  return [
    `M${round(x - width)} ${y}`,
    curve(x - width, y - down, x - across, y - height, x, y - height),
    curve(x + across, y - height, x + width, y - down, x + width, y),
    curve(x + width, y + down, x + across, y + height, x, y + height),
    curve(x - across, y + height, x - width, y + down, x - width, y),
    'Z',
  ].join('');
}

export const ellipse = (x: number, y: number, width: number, height: number) => area(drawEllipse(x, y, width, height));
export const circle = (x: number, y: number, radius: number) => ellipse(x, y, radius, radius);
export const ring = (x: number, y: number, radius: number) => line(drawEllipse(x, y, radius, radius));

export function sunRays(x: number, y: number, from: number, to: number): PictureShape {
  const rays = Array.from({ length: 12 }, (_, index) => {
    const angle = index * Math.PI / 6;
    const at = (distance: number) => `${(x + Math.cos(angle) * distance).toFixed(1)} ${(y + Math.sin(angle) * distance).toFixed(1)}`;

    return `M${at(from)}L${at(to)}`;
  });

  return line(rays.join(''));
}

export function tree(x: number, top: number, bottom: number, crownWidth: number): PictureShape[] {
  const height = bottom - top;
  const trunk = height * 0.07;

  return [
    areaBetween([x - trunk, top + height * 0.5], [x + trunk, top + height * 0.5], [x + trunk * 1.4, bottom], [x - trunk * 1.4, bottom]),
    ellipse(x, top + height * 0.37, crownWidth, height * 0.37),
  ];
}
