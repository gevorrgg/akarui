/**
 * What a reader needs to know about the learner to choose a text: every character they have met,
 * how strong it is, and the levels they study. It reads progress only and changes nothing; the
 * reading library itself lives outside the engine, in the app's reading pack.
 */
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import type { Learner } from '../../core/Learner.ts';
import { findKanaRow } from '../../content/kanaRows.ts';
import { readOptionalStrings } from '../requests.ts';
import { eligiblePracticeWords } from '../../training/WordPractice.ts';
import { isWordKnown } from '../../training/learningPlan.ts';
import { MASTERED_STRENGTH } from '../../core/memory.ts';
import { getOverallStrength } from '../../training/progress.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';

export function createReadingCommands(context: EngineContext): CommandTable {
  return {
    'reading.practice': request => {
      const words = readOptionalStrings(request, 'words') ?? [];
      context.ensureSymbolsLoaded(words.flatMap(word => [...word]));
      return { words: eligiblePracticeWords(context.library, context.requireLearner(), words) };
    },
    'reading.profile': () => describeReader(context),
    'reading.suggest': request => suggestReading(context.requireLearner(), request),
  };
}

function describeReader(context: EngineContext): unknown {
  const learner = context.requireLearner();
  const { script, levels } = learner.settings.study;

  const characters = learner.introducedSymbols.map(symbol => {
    const strength = getOverallStrength(learner, context.library, symbol, context.now);

    return { symbol, strength, isStrong: strength >= MASTERED_STRENGTH };
  });

  const knownWords = learner.shownWordTexts.filter(text => isWordKnown(learner.getWordProgress(text)!));
  return { characters, knownWords, studyScript: script, studyLevels: levels, strongStrength: MASTERED_STRENGTH };
}

/** The offline reader supplies unopened excerpts nearest the learner's level first. It never
 * sends full texts. Use actual word recall to break ties, not the ability to read each sign. */
function suggestReading(learner: Learner, request: EngineRequest) {
  const studied = [...new Set(readOptionalStrings(request, 'studied') ?? [])].filter(term => term.trim());
  const excerpts = readOptionalStrings(request, 'excerpts') ?? [];
  const shares = request.kanjiShares;
  if (!Array.isArray(shares) || excerpts.length > 60 || shares.length !== excerpts.length
    || shares.some(share => typeof share !== 'number' || share < 0 || share > 1)) {
    throw new EngineFailure('invalid-request', 'Supply at most 60 excerpts and a kanji share from 0 to 1 for each.');
  }

  const knownWords = learner.shownWordTexts.filter(text => isWordKnown(learner.getWordProgress(text)!));
  let best = { index: -1, matches: [] as string[] };
  let bestHasFamiliarWord = false;
  for (const [index, excerpt] of excerpts.entries()) {
    if (shares[index] < 0.85) continue;
    const matches = studied.filter(term => excerpt.includes(term));
    if (!matches.length || matches.length < best.matches.length || !isFamiliarExcerpt(learner, excerpt)) continue;
    const hasFamiliarWord = knownWords.some(word => excerpt.includes(word));
    if (matches.length > best.matches.length || (hasFamiliarWord && !bestHasFamiliarWord)) {
      best = { index, matches };
      bestHasFamiliarWord = hasFamiliarWord;
    }
  }
  return best;
}

/** Punctuation is neutral. In きゃく the first two code points form a single taught sound. */
function isFamiliarExcerpt(learner: Learner, excerpt: string): boolean {
  let total = 0;
  let familiar = 0;
  for (let index = 0; index < excerpt.length; index++) {
    const sign = excerpt[index];
    if (!/[ぁ-んァ-ン一-龯]/u.test(sign)) continue;
    const pair = excerpt.slice(index, index + 2);
    const combined = pair.length === 2 && findKanaRow(pair);
    if (combined) index++;
    total++;
    if (learner.isIntroduced(combined ? pair : sign)) familiar++;
  }
  return total > 0 && familiar * 10 >= total * 9;
}
