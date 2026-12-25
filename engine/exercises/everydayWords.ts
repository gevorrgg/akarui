/**
 * Questions about everyday words written in kana, such as これ and とても. Reading them is no test for someone
 * who knows kana, so these ask for the meaning, and for the word itself.
 */
import { hideTarget } from '../content/furiganaMarkup.ts';
import type { Word } from '../content/types.ts';
import { spellOutLongVowels, toHiragana } from '../core/kana.ts';
import { getWordSpeech } from '../core/speech.ts';
import { meaningsOverlap } from '../questions/meanings.ts';
import type { Prompt } from '../questions/types.ts';
import { FEWEST_WRONG_OPTIONS, getWrongOptionCount } from './distractors.ts';
import { createWordMeaningOption, describeMeaning } from './options.ts';
import { chooseSentenceOf } from './sentences.ts';
import { KANJI_ONLY, type Exercise, type ExerciseContext } from './types.ts';

/** Below this strength the meaning alone is asked; then sentences take turns with it. */
const DIFFICULTY_OF_SENTENCES = 0.4;

function findAskedWord({ library, onlyWordText }: ExerciseContext): Word | undefined {
  return library.everydayWords.find(({ text }) => text === onlyWordText);
}

/** Everyday words with other meanings. Those the learner was shown come first; others fill in only when they are too few. */
function chooseWrongWords({ library, random, shownWordTexts }: ExerciseContext, asked: Word, count: number): Word[] {
  const shuffled = random.shuffle([...library.everydayWords]);
  const shownFirst = [...shuffled.filter(({ text }) => shownWordTexts.has(text)), ...shuffled.filter(({ text }) => !shownWordTexts.has(text))];
  const chosen: Word[] = [];

  for (const candidate of shownFirst) {
    const isDistinct = [asked, ...chosen].every(other => other !== candidate && !meaningsOverlap(other.meanings, candidate.meanings));

    if (isDistinct && chosen.length < count) {
      chosen.push(candidate);
    }
  }

  return chosen;
}

/** What people type in Latin letters for loanwords: koohii for コーヒー, and pa-ti- for パーティー. */
function listOtherSpellings(reading: string): string[] {
  const withSimpleSounds = toHiragana(reading).replaceAll('てぃ', 'ち').replaceAll('でぃ', 'ぢ');

  return [reading, withSimpleSounds].flatMap(spelling => [spelling, spellOutLongVowels(spelling)]).filter(spelling => spelling !== reading);
}

/** A sentence with a gap for the word, or its meaning in English. */
function createPrompt(context: ExerciseContext, word: Word, difficulty: number): Prompt {
  const hint = `Starts with “${[...word.text][0]}” · ${[...word.text].length} kana`;
  const usesSentence = difficulty >= DIFFICULTY_OF_SENTENCES && context.random.chance(0.5);
  const sentence = usesSentence ? chooseSentenceOf(context, word, true) : null;

  if (!sentence) {
    return { kind: 'text', text: describeMeaning(word.meanings, 3), note: hint };
  }

  const { segments, translation } = sentence;

  return { kind: 'sentence', segments: hideTarget(segments), translation, target: 'hidden', note: `${describeMeaning(word.meanings)} · ${hint}` };
}

export const everydayWordExercises: Exercise[] = [
  {
    id: 'everyday-word-meaning',
    name: 'Everyday words',
    category: 'vocabulary',
    description: 'A common word written in kana, such as とても. Choose what it means.',
    trains: 'Knowing the words that every sentence is built from',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 2,
    evidence: 0.6,
    targetSkills: ['vocabulary'],
    isAboutEverydayWords: true,
    generate(context, character, { skill, difficulty }) {
      const word = findAskedWord(context);
      const wrongWords = word ? chooseWrongWords(context, word, getWrongOptionCount(difficulty)) : [];

      if (!word || wrongWords.length < FEWEST_WRONG_OPTIONS) {
        return null;
      }

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'What does this word mean?',
        prompt: { kind: 'word', wordText: word.text },
        options: context.random.shuffle([word, ...wrongWords]).map(createWordMeaningOption),
        solution: word.text,
        layout: 'list',
        wordText: word.text,
        isAboutEverydayWord: true,
        speech: getWordSpeech(word),
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'everyday-word-recall',
    name: 'Recall everyday words',
    category: 'vocabulary',
    description: 'A meaning, or a sentence with a gap. Type the common kana word that belongs there.',
    trains: 'Recalling common words without options',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 4,
    evidence: 1,
    targetSkills: ['vocabulary'],
    isAboutEverydayWords: true,
    generate(context, character, { skill, difficulty }) {
      const word = findAskedWord(context);

      if (!word) {
        return null;
      }

      const wordsWithSameMeaning = context.library.everydayWords.filter(other => other !== word && meaningsOverlap(other.meanings, word.meanings));
      const prompt = createPrompt(context, word, difficulty);

      return {
        kind: 'typing',
        symbol: character.symbol,
        skill,
        instruction: prompt.kind === 'sentence' ? 'Type the missing word.' : 'Type this in Japanese.',
        prompt,
        input: 'kana',
        solution: word.reading,
        alsoAccepted: listOtherSpellings(word.reading),
        synonyms: wordsWithSameMeaning.map(({ text }) => text),
        wordText: word.text,
        isAboutEverydayWord: true,
        speech: getWordSpeech(word),
      };
    },
  },
];
