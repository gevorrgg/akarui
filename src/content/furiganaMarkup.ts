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

export function getText(segments: FuriganaSegment[]): string {
  return segments.map(segment => segment.text).join('');
}

export function getReading(segments: FuriganaSegment[]): string {
  return segments.map(segment => segment.reading ?? segment.text).join('');
}
