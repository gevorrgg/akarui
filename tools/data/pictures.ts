/**
 * Pictures that help to remember simple kanji, drawn by hand for Akarui. A picture lies in the 109 by 109 box of
 * the strokes, so the kanji can be drawn right on top of it: the peaks of 山 stand on the peaks of a mountain.
 * They are memory aids, not a history of the characters. `npm run pictures` writes public/content/pictures.json.
 */
import type { KanjiPicture, PictureShape } from '../../engine/content/types.ts';

type Position = [x: number, y: number];

/** How far the control points of a Bézier curve lie from its ends to make a quarter of a circle. */
const CIRCLE_CURVE = 0.5523;

const area = (path: string): PictureShape => ({ path, isFilled: true });
const line = (path: string): PictureShape => ({ path, isFilled: false });

function areaBetween(...corners: Position[]): PictureShape {
  return area(`M${corners.map(([x, y]) => `${x} ${y}`).join('L')}Z`);
}

function rectangle(left: number, top: number, right: number, bottom: number): PictureShape {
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

const ellipse = (x: number, y: number, width: number, height: number) => area(drawEllipse(x, y, width, height));
const circle = (x: number, y: number, radius: number) => ellipse(x, y, radius, radius);
const ring = (x: number, y: number, radius: number) => line(drawEllipse(x, y, radius, radius));

function sunRays(x: number, y: number, from: number, to: number): PictureShape {
  const rays = Array.from({ length: 12 }, (_, index) => {
    const angle = index * Math.PI / 6;
    const at = (distance: number) => `${(x + Math.cos(angle) * distance).toFixed(1)} ${(y + Math.sin(angle) * distance).toFixed(1)}`;

    return `M${at(from)}L${at(to)}`;
  });

  return line(rays.join(''));
}

function tree(x: number, top: number, bottom: number, crownWidth: number): PictureShape[] {
  const height = bottom - top;
  const trunk = height * 0.07;

  return [
    areaBetween([x - trunk, top + height * 0.5], [x + trunk, top + height * 0.5], [x + trunk * 1.4, bottom], [x - trunk * 1.4, bottom]),
    ellipse(x, top + height * 0.37, crownWidth, height * 0.37),
  ];
}

export const KANJI_PICTURES: Record<string, KanjiPicture> = {
  日: { hint: 'The sun, with a line across its middle.', shapes: [circle(56, 56, 41), sunRays(56, 56, 45, 52)] },
  月: { hint: 'A crescent moon.', shapes: [area('M72 6C32 4 6 32 10 62C14 94 56 114 94 88C64 92 44 72 46 48C47 30 58 16 72 6Z')] },
  山: {
    hint: 'A mountain with three peaks.',
    shapes: [areaBetween([3, 94], [21, 44], [36, 68], [54, 6], [74, 60], [89, 38], [106, 94]), line('M45 36L51 42L55 36L60 43L65 35')],
  },
  川: {
    hint: 'A river flows between its banks.',
    shapes: [area('M20 6C32 34 28 72 4 104L104 104C98 72 100 34 96 6Z'), line('M34 34C38 29 42 39 47 34M64 48C68 43 72 53 77 48M30 82C35 77 39 87 45 82M62 88C66 83 71 93 77 88')],
  },
  火: { hint: 'A flame, with a spark on each side.', shapes: [area('M54 3C60 24 96 34 98 66C100 92 78 106 55 106C30 106 8 92 11 64C13 46 24 38 25 22C36 28 42 34 44 42C50 32 54 18 54 3Z')] },
  水: { hint: 'A drop of water that splashes to both sides.', shapes: [area('M54 3C68 28 98 46 98 70C98 94 78 106 54 106C30 106 10 94 10 70C10 46 40 28 54 3Z')] },
  木: { hint: 'A tree with its trunk and branches.', shapes: tree(53, 4, 106, 46) },
  土: {
    hint: 'A plant comes up out of the earth.',
    shapes: [
      area('M3 90C22 74 40 71 54 72C70 71 90 76 106 90L106 105L3 105Z'),
      area('M53 48C35 48 25 37 25 26C43 25 53 34 53 48Z'), area('M53 40C70 40 81 29 81 18C63 17 53 26 53 40Z'),
    ],
  },
  人: {
    hint: 'A person walking on two legs.',
    shapes: [areaBetween([46, 22], [62, 22], [62, 48], [101, 90], [88, 101], [52, 64], [22, 101], [6, 90], [40, 50]), circle(54, 12, 10)],
  },
  子: {
    hint: 'A small child with a big head and arms stretched out.',
    shapes: [
      areaBetween([6, 45], [44, 41], [44, 56], [7, 58]), areaBetween([64, 39], [101, 37], [102, 51], [64, 54]),
      area('M40 40C32 66 40 92 55 106C70 94 76 66 68 40Z'), circle(54, 23, 20),
    ],
  },
  女: {
    hint: 'A woman in a wide skirt, holding out her arms.',
    shapes: [
      areaBetween([6, 45], [44, 40], [44, 54], [7, 57]), areaBetween([62, 39], [102, 38], [102, 52], [62, 54]),
      area('M42 26L64 26L66 52C76 70 88 86 96 101L10 101C22 86 34 70 40 52Z'), circle(53, 14, 11),
    ],
  },
  大: {
    hint: 'Someone stretches arms and legs wide: this big!',
    shapes: [areaBetween([8, 41], [40, 36], [40, 22], [58, 22], [58, 35], [92, 32], [93, 48], [62, 52], [101, 92], [88, 104], [50, 64], [24, 104], [8, 93], [38, 53], [9, 57]), circle(49, 12, 10)],
  },
  小: {
    hint: 'Someone small, with the arms held down.',
    shapes: [areaBetween([42, 26], [68, 26], [104, 72], [93, 82], [66, 52], [64, 98], [46, 98], [45, 52], [17, 82], [6, 73]), circle(55, 14, 11)],
  },
  中: {
    hint: 'An arrow goes right through the middle of a box.',
    shapes: [rectangle(13, 28, 96, 74), line('M54 4L54 105M42 92L54 105L66 92')],
  },
  上: {
    hint: 'The arrow points up, above the ground.',
    shapes: [rectangle(4, 86, 105, 104), areaBetween([54, 3], [84, 36], [65, 36], [65, 86], [43, 86], [43, 36], [24, 36])],
  },
  下: {
    hint: 'The arrow points down, below the line.',
    shapes: [rectangle(4, 6, 105, 24), areaBetween([43, 24], [65, 24], [65, 72], [84, 72], [54, 106], [24, 72], [43, 72])],
  },
  入: { hint: 'The way in: the open door of a tent.', shapes: [areaBetween([48, 6], [106, 101], [3, 101]), areaBetween([52, 46], [80, 101], [28, 101])] },
  出: {
    hint: 'A plant grows up and out of its pot.',
    shapes: [
      areaBetween([10, 64], [98, 64], [88, 104], [20, 104]), area('M53 62C32 62 20 48 20 32C42 30 53 42 53 62Z'),
      area('M53 58C76 58 90 44 90 26C66 26 53 38 53 58Z'), area('M53 40C42 30 42 14 53 4C64 14 64 30 53 40Z'),
    ],
  },
  本: {
    hint: 'A tree with a mark at its root. The paper of a book comes from trees.',
    shapes: [...tree(53, 4, 92, 46), area('M4 92C22 84 36 82 53 82C72 82 90 84 105 92L105 105L4 105Z')],
  },
  雨: {
    hint: 'Drops of rain fall from a cloud.',
    shapes: [
      area('M20 48C-2 48 0 22 20 22C24 2 54 -1 62 13C80 4 100 16 94 30C110 34 106 50 90 48Z'),
      ...([[34, 62], [34, 84], [74, 60], [74, 82]] as Position[]).map(([x, y]) => area(`M${x - 4} ${y - 6}C${x + 10} ${y + 2} ${x + 12} ${y + 14} ${x + 2} ${y + 14}C${x - 8} ${y + 14} ${x - 7} ${y + 2} ${x - 4} ${y - 6}Z`)),
    ],
  },
  車: {
    hint: 'A cart from above: the body, the axle, and a wheel on each side.',
    shapes: [rectangle(49, 5, 59, 105), rectangle(18, 34, 90, 68), rectangle(12, 14, 96, 30), rectangle(6, 70, 102, 86)],
  },
  休: {
    hint: 'A person leans against a tree to rest.',
    shapes: [...tree(66, 4, 104, 38), areaBetween([24, 26], [40, 26], [38, 104], [22, 104], [22, 56], [8, 66], [3, 56]), circle(34, 15, 10)],
  },
  見: {
    hint: 'A big eye on two legs goes around to see.',
    shapes: [
      areaBetween([34, 58], [50, 58], [22, 106], [4, 102]), areaBetween([54, 58], [70, 58], [70, 88], [102, 82], [102, 105], [54, 105]),
      area('M4 38C26 2 78 2 101 38C78 74 26 74 4 38Z'), ring(52, 38, 14),
    ],
  },
  口: { hint: 'A wide open mouth.', shapes: [area('M3 54C22 20 40 18 55 28C70 18 88 18 106 50C90 96 22 100 3 54Z'), line('M18 54C36 38 74 38 92 51C74 82 36 84 18 54Z')] },
  目: { hint: 'An eye turned upright, with the iris in the middle.', shapes: [area('M55 2C100 28 100 82 55 107C10 82 10 28 55 2Z'), ring(55, 54, 17)] },
  手: {
    hint: 'A hand with its fingers spread.',
    shapes: [area('M36 106L33 82L8 62C1 55 10 45 18 50L32 60L27 22C27 12 39 11 41 21L45 46L47 10C48 1 60 1 60 10L60 45L67 15C70 6 81 9 79 19L74 50L86 32C91 25 101 31 97 40L80 80L77 106Z')],
  },
  足: { hint: 'The knee, and below it the leg and the foot.', shapes: [area('M26 6L78 6C82 30 72 46 72 62L100 82C109 92 104 104 92 104L12 104C6 90 24 76 27 60C30 44 22 28 26 6Z')] },
  力: { hint: 'A bent arm shows its muscles: power.', shapes: [area('M46 24L70 24L66 48C80 36 102 48 99 72C96 98 72 108 48 104L4 102L10 82L40 76Z'), circle(58, 16, 13)] },
  田: {
    hint: 'A rice field from above, divided into plots.',
    shapes: [rectangle(8, 14, 101, 98), line('M34 48L29 38M34 48L39 38M74 45L69 35M74 45L79 35M36 78L31 68M36 78L41 68M73 76L68 66M73 76L78 66')],
  },
  犬: {
    hint: 'A dog. The small stroke is its ear, pricked up.',
    shapes: [
      area('M20 38C18 10 90 10 90 38C90 58 88 66 84 78C78 106 32 106 26 78C22 66 20 58 20 38Z'), area('M26 22C8 22 0 48 8 66C20 64 26 48 28 34Z'),
      area('M64 18C66 2 88 -2 96 8C100 24 96 36 88 42Z'), circle(38, 54, 3), circle(71, 54, 3), ellipse(55, 80, 8, 6),
    ],
  },
  鳥: {
    hint: 'A bird: its head on top, its wing in the middle, its claws below.',
    shapes: [
      line('M40 84L36 105M58 86L56 105'), areaBetween([30, 16], [8, 27], [31, 34]),
      area('M28 26C28 0 74 0 74 26C74 40 80 46 90 52L107 74C100 92 66 96 46 90C28 82 26 54 28 26Z'), circle(44, 22, 3), line('M50 56C62 54 78 58 88 70C74 76 56 74 50 56Z'),
    ],
  },
  牛: {
    hint: 'The head of a cow, with a horn on top.',
    shapes: [
      area('M34 36C10 38 4 18 14 4C18 18 30 22 44 26Z'), area('M74 36C98 38 104 18 94 4C90 18 78 22 64 26Z'),
      area('M34 46C20 38 6 46 3 58C16 66 30 62 38 56Z'), area('M74 46C88 38 102 46 105 58C92 66 78 62 70 56Z'),
      area('M32 32C44 24 64 24 76 32L72 84C68 108 40 108 36 84Z'), circle(44, 50, 3), circle(64, 50, 3),
    ],
  },
  魚: {
    hint: 'A fish standing up: its head on top, its scales in the middle, its tail below.',
    shapes: [area('M54 3C94 22 104 58 66 82L100 106L55 98L8 106L42 82C6 58 16 22 54 3Z'), circle(38, 30, 3)],
  },
  心: { hint: 'A heart.', shapes: [area('M54 102C6 72 -2 44 8 24C20 4 46 10 54 32C62 10 90 4 101 24C110 44 102 72 54 102Z')] },
  立: {
    hint: 'A person stands on the ground.',
    shapes: [
      rectangle(3, 86, 106, 104),
      areaBetween([12, 31], [44, 28], [44, 22], [62, 22], [62, 27], [96, 27], [96, 41], [82, 43], [68, 86], [54, 86], [54, 58], [50, 86], [36, 86], [26, 45], [12, 45]),
      circle(53, 12, 10),
    ],
  },
  明: {
    hint: 'The sun and the moon side by side: bright.',
    shapes: [circle(33, 50, 22), sunRays(33, 50, 25, 30), area('M92 6C62 8 48 32 50 58C52 88 78 110 106 94C86 90 76 74 76 50C76 32 82 16 92 6Z')],
  },
  林: { hint: 'Two trees: a small wood.', shapes: [...tree(32, 10, 104, 27), ...tree(75, 8, 104, 30)] },
  森: { hint: 'Three trees: a forest.', shapes: [...tree(53, 2, 62, 32), ...tree(28, 38, 106, 25), ...tree(79, 38, 106, 27)] },
  門: { hint: 'A gate with two doors.', shapes: [rectangle(9, 6, 53, 103), rectangle(53, 6, 100, 103), circle(46, 62, 3), circle(60, 62, 3)] },
  石: {
    hint: 'A stone that fell from a cliff.',
    shapes: [areaBetween([3, 14], [104, 10], [104, 30], [48, 34], [22, 84], [3, 92]), area('M28 60C36 42 82 40 95 54C105 70 98 94 82 98L42 100C26 96 22 78 28 60Z')],
  },
};
