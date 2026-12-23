import { CONFUSABLE_GROUPS } from './curated.ts';
import type { DictionaryKanji } from './kanjidic.ts';
import type { SourceFiles } from './sources.ts';

const MAXIMUM_SIMILAR = 12;
const GUARANTEED_SIMILAR = 6;
const CLEARLY_SIMILAR = 0.25;

function readRadicalLists(sources: SourceFiles): Map<string, string[]> {
  const lines = sources.readCompressedText('kradfile.gz', 'euc-jp').split('\n');
  const entries = lines.filter(line => line.slice(1, 4) === ' : ');

  return new Map(entries.map(line => [line[0], line.slice(4).trim().split(' ')]));
}

export function findConfusable(symbol: string, groups: string[]): string[] {
  const groupsWithSymbol = groups.filter(group => group.includes(symbol));

  const confusable = groupsWithSymbol.flatMap(group => [...group]).filter(other => other !== symbol);

  return [...new Set(confusable)];
}

/** Fills in `similar`: known confusions first, then kanji sharing the most structure. */
export function assignSimilarKanji(allKanji: DictionaryKanji[], sources: SourceFiles): void {
  const radicalLists = readRadicalLists(sources);
  const available = new Map(allKanji.map(kanji => [kanji.symbol, kanji]));
  const features = new Map<string, Set<string>>();
  const mainParts = new Map<string, Set<string>>();
  const kanjiByFeature = new Map<string, DictionaryKanji[]>();

  for (const kanji of allKanji) {
    const kanjiFeatures = new Set([...(radicalLists.get(kanji.symbol) ?? []), ...kanji.components]);
    features.set(kanji.symbol, kanjiFeatures);
    mainParts.set(kanji.symbol, new Set(kanji.parts.map(part => part.component)));

    for (const feature of kanjiFeatures) {
      const sharing = kanjiByFeature.get(feature) ?? [];
      sharing.push(kanji);
      kanjiByFeature.set(feature, sharing);
    }
  }

  function scoreSimilarity(first: DictionaryKanji, second: DictionaryKanji): number {
    const firstFeatures = features.get(first.symbol)!;
    const secondFeatures = features.get(second.symbol)!;
    const sharedCount = firstFeatures.intersection(secondFeatures).size;
    const combinedCount = firstFeatures.union(secondFeatures).size;
    const sharedStructure = sharedCount / combinedCount;

    const sharesMainPart = !mainParts.get(first.symbol)!.isDisjointFrom(mainParts.get(second.symbol)!);
    const sharesLayout = first.shapePattern[0] === second.shapePattern[0];
    const strokeDifference = Math.abs(first.strokeCount - second.strokeCount);

    return sharedStructure + (sharesMainPart ? 0.35 : 0) + (sharesLayout ? 0.15 : 0) - strokeDifference * 0.05;
  }

  for (const kanji of allKanji) {
    const related = new Set([...features.get(kanji.symbol)!].flatMap(feature => kanjiByFeature.get(feature)!));
    related.delete(kanji);

    // Prefer look-alikes that are at least as common as the learner's own level.
    const scored = [...related].map(other => {
      const obscurityPenalty = other.level === 0 && kanji.level > 0 ? 0.3 : 0;
      return { symbol: other.symbol, score: scoreSimilarity(kanji, other) - obscurityPenalty };
    });
    const mostSimilar = scored.sort((first, second) => second.score - first.score).slice(0, 10);
    const computed = mostSimilar.filter((other, rank) => rank < GUARANTEED_SIMILAR || other.score > CLEARLY_SIMILAR);

    const confusable = findConfusable(kanji.symbol, CONFUSABLE_GROUPS).filter(other => available.has(other));
    const combined = new Set([...confusable, ...computed.map(other => other.symbol)]);
    kanji.similar = [...combined].slice(0, MAXIMUM_SIMILAR);
  }
}
