/** Short checks of what was just shown. These use the ordinary question formats, not the review schedule. */
import { getMainPronunciation } from '../content/ContentLibrary.ts';
import { findKanaRow } from '../content/kanaRows.ts';
import type { Character } from '../content/types.ts';
import { toRomaji } from '../core/kana.ts';
import type { RandomSource } from '../core/random.ts';
import { WRONG_OPTION_COUNT } from '../exercises/distractors.ts';
import { findExercise } from '../exercises/index.ts';
import { getKanaSpeech } from '../exercises/readings.ts';
import { meaningsOverlap } from '../questions/meanings.ts';
import type { AnswerOption, ChoiceQuestion, PairingQuestion } from '../questions/types.ts';
import type { ChosenQuestion } from './QuestionPicker.ts';
import type { TrainingOptions } from './trainingOptions.ts';

type CheckOptions = Pick<TrainingOptions, 'library' | 'learner' | 'random' | 'onlySymbols' | 'getKanjiLesson'>;

function firstLabel(character: Character): string {
  return character.script === 'kanji' ? character.meanings[0] : character.romaji;
}

function isDistinct(candidate: Character, other: Character): boolean {
  if (firstLabel(candidate).toLowerCase() === firstLabel(other).toLowerCase()) {
    return false;
  }

  if (candidate.script === 'kanji') {
    return !meaningsOverlap(candidate.meanings, other.meanings);
  }

  // Besides じ and ぢ, exclude お and を: their cards say "o" and "wo" but they sound alike.
  return toRomaji(candidate.symbol) !== toRomaji(other.symbol);
}

/** Do not give away a combined sound among single vowels, or a long gloss among three short ones. */
function fitsOtherLabels(target: Character, candidate: Character): boolean {
  if (candidate.script !== target.script || !firstLabel(candidate)) {
    return false;
  }

  if (target.script === 'kanji') {
    return Math.abs(firstLabel(target).length - firstLabel(candidate).length) <= 4;
  }

  return target.kanaGroup === candidate.kanaGroup && target.romaji.length === candidate.romaji.length;
}

/** First use the cards already met in this lesson. Unseen cards may supply labels, never symbols. */
function chooseAlternatives(options: CheckOptions, target: Character, introduced: readonly Character[], priority: readonly Character[]): Character[] {
  const { library, learner, random, onlySymbols } = options;
  const rowOrLesson = target.script === 'kanji'
    ? onlySymbols ?? options.getKanjiLesson?.(target.symbol) ?? []
    : findKanaRow(target.symbol)?.symbols ?? [];
  const chosen: Character[] = [];

  function consider(candidates: readonly Character[]): void {
    for (const candidate of random.shuffle(candidates)) {
      if (candidate.symbol === target.symbol || candidate.script !== target.script || !firstLabel(candidate)) {
        continue;
      }

      if (isDistinct(candidate, target) && chosen.every(other => isDistinct(candidate, other))) {
        chosen.push(candidate);

        if (chosen.length === WRONG_OPTION_COUNT) {
          return;
        }
      }
    }
  }

  const fromLesson = rowOrLesson.flatMap(symbol => library.find(symbol) ?? []);
  const isKnown = (card: Character) => learner.isIntroduced(card.symbol);
  const isSimilar = (card: Character) => fitsOtherLabels(target, card);
  consider(priority);
  if (chosen.length < WRONG_OPTION_COUNT) consider(fromLesson.filter(isKnown));
  if (chosen.length < WRONG_OPTION_COUNT) {
    consider(introduced.filter(isKnown));
  }
  if (chosen.length < WRONG_OPTION_COUNT) {
    const known = learner.introducedSymbols.flatMap(symbol => library.find(symbol) ?? []);
    consider(known.filter(isSimilar));
  }

  if (chosen.length < WRONG_OPTION_COUNT) {
    consider(fromLesson.filter(isSimilar));
  }
  if (chosen.length < WRONG_OPTION_COUNT) {
    const peers = library.getPeers(target);
    consider(peers.filter(isSimilar));

    // Some groups have fewer than four spellings of one length, e.g. ja / ju / jo.
    if (chosen.length < WRONG_OPTION_COUNT) {
      consider(target.script === 'kanji' ? peers : peers.filter(card => card.kanaGroup === target.kanaGroup));
    }
  }

  return chosen;
}

/** One easy choice after confirming a character card. Kana are not spoken until after the answer. */
export function createIntroductionCheck(options: CheckOptions, character: Character, introduced: readonly Character[], priority: readonly Character[] = []): ChosenQuestion | null {
  if (!firstLabel(character)) {
    return null;
  }

  const { library, learner, random } = options;
  const { symbol, script } = character;
  const isKanji = script === 'kanji';
  const alternatives = chooseAlternatives(options, character, introduced, priority);

  if (alternatives.length !== WRONG_OPTION_COUNT) {
    return null;
  }

  const choices = [character, ...alternatives].map((card, index): AnswerOption => {
    const label = firstLabel(card);
    if (card !== character && !learner.isIntroduced(card.symbol)) {
      return { value: `other-${index}`, label, style: 'text' };
    }

    return { value: card.symbol, symbol: card.symbol, label, explanation: card.symbol, style: 'text' };
  });

  const question: ChoiceQuestion = {
    kind: 'choice',
    symbol,
    skill: 'recognition',
    instruction: isKanji ? 'What does this kanji mean?' : 'Which sound is this?',
    prompt: { kind: 'card', symbol, askedRow: isKanji ? 'meaning' : null, showsRows: false },
    options: random.shuffle(choices),
    solution: symbol,
    layout: isKanji ? 'list' : 'grid',
    speech: isKanji ? getMainPronunciation(library, character, learner.getPreferredReadings(symbol)) : getKanaSpeech(symbol),
  };

  return { exercise: findExercise(isKanji ? 'kanji-meaning' : 'kana-romaji')!, question };
}

/** Only the first three meanings appear on the card. Prefer a gloss that belongs to just one card. */
export function choosePairLabels(characters: readonly Character[]): Map<string, string> {
  const choices = new Map<string, Map<string, string>>();
  const uses = new Map<string, number>();
  const labels = new Map<string, string>();

  for (const character of characters) {
    if (choices.has(character.symbol) || !firstLabel(character)) {
      continue;
    }

    const offered = character.script === 'kanji'
      ? new Map(character.meanings.slice(0, 3).filter(Boolean).map(label => [label.toLowerCase(), label]))
      : new Map([[toRomaji(character.symbol), character.romaji]]);

    choices.set(character.symbol, offered);
    for (const key of offered.keys()) {
      uses.set(key, (uses.get(key) ?? 0) + 1);
    }
  }

  const owners = new Map<string, string>();

  // Reserve the only possible label of a card before assigning those with alternatives.
  const fewestChoicesFirst = [...choices].toSorted(([, first], [, second]) => first.size - second.size);
  for (const [symbol, offered] of fewestChoicesFirst) {
    const keys = [...offered.keys()].toSorted((first, second) => uses.get(first)! - uses.get(second)!);
    // Don't offer a label if swapping it with an earlier card's would also be correct.
    const earlierMatches = keys.flatMap(key => owners.get(key) ?? []);
    const available = keys.find(key => !owners.has(key) && !earlierMatches.some(owner => choices.get(owner)!.has(key)));

    if (available) {
      owners.set(available, symbol);
      labels.set(symbol, offered.get(available)!);
    }
  }

  return new Map([...choices.keys()].filter(symbol => labels.has(symbol)).map(symbol => [symbol, labels.get(symbol)!]));
}

/** One shuffled board of new symbols and their meanings or sounds. One pair alone would give itself away. */
export function createIntroductionMix(characters: readonly Character[], random: RandomSource): ChosenQuestion | null {
  const labels = choosePairLabels(characters);

  if (labels.size < 2) {
    return null;
  }

  const symbols = [...labels.keys()];
  const leftOrder = random.shuffle(symbols);
  const rightOrder = random.shuffle(symbols);

  if (leftOrder.every((symbol, index) => symbol === rightOrder[index])) {
    rightOrder.push(rightOrder.shift()!);
  }

  const isKanji = characters[0].script === 'kanji';
  const question: PairingQuestion = {
    kind: 'pairing',
    symbol: symbols[0],
    skill: 'recognition',
    instruction: isKanji ? 'Match each kanji with its meaning.' : 'Match each kana with its sound.',
    pairs: [...labels].map(([symbol, right]) => ({ id: symbol, symbol, left: symbol, right })),
    leftOrder,
    rightOrder,
    leftIsMarkup: false,
    showsReadings: false,
    rightIsJapanese: false,
  };

  return { exercise: findExercise('match-pairs')!, question };
}
