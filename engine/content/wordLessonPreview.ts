/** A complete, compact spelling identifies the row. Prefer the first one that fits
 * the three-sign column. A longer spelling is never split or replaced by its reading.
 */
function representativeWord(texts: string[]): string {
  let shortest = texts[0] ?? '';
  for (const text of texts) {
    if ([...text].length <= 3) return text;
    if ([...text].length < [...shortest].length) shortest = text;
  }
  return shortest;
}

/** A few whole dictionary glosses, starting with the preview's meaning. The
 * actual lesson and its detailed preview always retain the original order.
 */
export function wordLessonPreview(texts: string[], meaningOf: (text: string) => string | undefined) {
  const preview = representativeWord(texts);
  const meanings = new Set<string>();
  let length = 0;
  for (const text of preview ? [preview, ...texts] : []) {
    const meaning = meaningOf(text);
    if (!meaning || meanings.has(meaning)) continue;
    if (length && length + meaning.length > 56) continue;
    meanings.add(meaning);
    length += meaning.length + 2;
    if (meanings.size === 4) break;
  }
  return { preview, description: [...meanings].join(', ') };
}
