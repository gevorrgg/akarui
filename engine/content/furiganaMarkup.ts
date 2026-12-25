export interface FuriganaSegment {
  text: string;
  reading: string | null;
  /** Inside the brackets that mark the word an example sentence is about. */
  isTarget: boolean;
}

/** Parses "{食|た}べ[{物|もの}]". */
export function parseFurigana(markup: string): FuriganaSegment[] {
  const segments: FuriganaSegment[] = [];
  let isTarget = false;

  for (const token of markup.matchAll(/\{([^|]+)\|([^}]+)\}|[[\]]|[^{}[\]]+/g)) {
    const [matchedText, kanji, reading] = token;

    if (matchedText === '[' || matchedText === ']') {
      isTarget = matchedText === '[';
      continue;
    }

    if (kanji) {
      segments.push({ text: kanji, reading, isTarget });
    } else {
      segments.push({ text: matchedText, reading: null, isTarget });
    }
  }

  return segments;
}

const GAP = '＿＿';

/** The sentence with a gap for the word it is about, so that no app can show the answer by mistake. */
export function hideTarget(segments: FuriganaSegment[]): FuriganaSegment[] {
  const withGap: FuriganaSegment[] = [];

  for (const segment of segments) {
    const isGapAlreadyOpen = segment.isTarget && withGap.at(-1)?.isTarget === true;

    if (!segment.isTarget) {
      withGap.push(segment);
    } else if (!isGapAlreadyOpen) {
      withGap.push({ text: GAP, reading: null, isTarget: true });
    }
  }

  return withGap;
}

export function getText(segments: FuriganaSegment[]): string {
  return segments.map(segment => segment.text).join('');
}

export function getReading(segments: FuriganaSegment[]): string {
  return segments.map(segment => segment.reading ?? segment.text).join('');
}
