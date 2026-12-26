/** A combined sound is drawn left to right in the same 109-unit box as a single character. */
const GRID_SIZE = 109;
const FULL_SIZE: Record<string, string> = { ゃ: 'や', ゅ: 'ゆ', ょ: 'よ', ャ: 'ヤ', ュ: 'ユ', ョ: 'ヨ' };

// The source drawings include white margins. Let those overlap, retaining enough detail for ぴ's circle.
const BASE_SCALE = 0.7;
const SMALL_SCALE = 0.43;
const BASE_TOP = GRID_SIZE * (1 - BASE_SCALE) / 2;
const SMALL_LEFT = GRID_SIZE * (1 - SMALL_SCALE);
const SMALL_TOP = BASE_TOP + GRID_SIZE * (BASE_SCALE - SMALL_SCALE);

/** Keep the original Bézier curves for native drawing. Absolute points move; relative offsets only scale. */
function fitStroke(path: string, scale: number, left: number, top: number): string {
  return path.replace(/([A-Za-z])([^A-Za-z]*)/g, (_, command: string, argumentsText: string, offset: number) => {
    const numbers = argumentsText.match(/-?\d*\.?\d+/g) ?? [];
    const coordinates = numbers.map((number, index) => {
      const absolute = command === command.toUpperCase() || (offset === 0 && command === 'm' && index < 2);
      const translation = index % 2 === 0 ? left : top;
      const value = Number(number) * scale + (absolute ? translation : 0);

      return Math.round(value * 1000) / 1000;
    });

    return command + coordinates.join(',');
  });
}

/** Write the base first (including any voicing marks), then a smaller や, ゆ or よ at its baseline. */
export function composeKanaStrokes(symbol: string, strokes: ReadonlyMap<string, string[]>): string[] {
  const base = strokes.get(symbol[0]);
  const small = strokes.get(FULL_SIZE[symbol[1]]);

  if (!base?.length || !small?.length) {
    return [];
  }

  return [
    ...base.map(path => fitStroke(path, BASE_SCALE, 0, BASE_TOP)),
    ...small.map(path => fitStroke(path, SMALL_SCALE, SMALL_LEFT, SMALL_TOP)),
  ];
}
