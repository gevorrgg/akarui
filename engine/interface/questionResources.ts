/** What a question needs besides itself: the cards, words and strokes it shows. */
import type { ContentLibrary } from '../content/ContentLibrary.ts';
import { isKanji } from '../core/kana.ts';
import type { Learner } from '../core/Learner.ts';
import type { Prompt, Question } from '../questions/types.ts';
import { presentCard, presentKanaWord, presentStrokes, presentWord, type CardPresentation, type StrokePresentation, type WordPresentation } from './presentation.ts';

export interface QuestionResources {
  cards: Record<string, CardPresentation>;
  words: Record<string, WordPresentation>;
  strokes: Record<string, StrokePresentation>;
  /** Names of kanji components, for tile questions that show them. */
  componentNames: Record<string, string>;
}

function listPromptSymbols(prompt: Prompt): string[] {
  switch (prompt.kind) {
    case 'card':
    case 'pair':
    case 'flash':
    case 'partial-kanji':
      return [prompt.symbol];
    case 'family':
      return [prompt.symbol, ...prompt.relatives];
    case 'word':
      return prompt.showsKanjiMeanings ? [...prompt.wordText].filter(isKanji) : [];
    default:
      return [];
  }
}

function listPromptWords(prompt: Prompt): string[] {
  if (prompt.kind === 'word') {
    return [prompt.wordText];
  }

  if (prompt.kind === 'audio' && prompt.wordText) {
    return [prompt.wordText];
  }

  return [];
}

function listPrompts(question: Question): Prompt[] {
  const prompts: Prompt[] = [];

  if ('prompt' in question) {
    prompts.push(question.prompt);
  }

  if (question.kind === 'choice' && question.revealedPrompt) {
    prompts.push(question.revealedPrompt);
  }

  return prompts;
}

function listQuestionSymbols(question: Question): string[] {
  const promptSymbols = listPrompts(question).flatMap(listPromptSymbols);
  const optionSymbols: string[] = [];

  if (question.kind === 'choice' || question.kind === 'selection') {
    for (const option of question.options) {
      if (option.symbol) {
        optionSymbols.push(option.symbol);
      }
    }
  }

  if (question.kind === 'pairing') {
    optionSymbols.push(...question.pairs.map(pair => pair.symbol));
  }

  if (question.kind === 'passage') {
    optionSymbols.push(...question.goals.map(goal => goal.symbol));
  }

  return [question.symbol, ...promptSymbols, ...optionSymbols];
}

/** The characters whose strokes are drawn or shown. */
function listSymbolsWithStrokes(question: Question): string[] {
  const isDrawingQuestion = question.kind === 'drawing' || question.kind === 'stroke-order';
  const showsPartialKanji = listPrompts(question).some(prompt => prompt.kind === 'partial-kanji');

  if (question.kind === 'word-drawing') {
    return question.parts.filter(part => part.isDrawn).map(part => part.text);
  }

  return isDrawingQuestion || showsPartialKanji ? [question.symbol] : [];
}

/** Cards for every character, and every word, that the question or its result mentions. */
export function collectQuestionResources(library: ContentLibrary, learner: Learner, question: Question): QuestionResources {
  const resources: QuestionResources = { cards: {}, words: {}, strokes: {}, componentNames: {} };
  // A word exercise only needs its prompt and drawing paths. Extra character cards can reveal
  // the answer or show unrelated words with characters the learner has never seen.
  const symbols = new Set(question.wordSkill ? [] : listQuestionSymbols(question));

  for (const symbol of symbols) {
    const character = library.find(symbol);

    if (character) {
      resources.cards[symbol] = presentCard(library, learner, character);
    }
  }

  const wordTexts = new Set(listPrompts(question).flatMap(listPromptWords));

  if (question.wordText && !question.wordSkill) {
    wordTexts.add(question.wordText);
  }

  for (const text of wordTexts) {
    const word = library.findWord(text);

    if (word) {
      const studiesKana = !question.isAboutEverydayWord && library.find(question.symbol)?.script !== 'kanji';
      resources.words[text] = studiesKana ? presentKanaWord(word) : presentWord(word);
    }
  }

  for (const symbol of listSymbolsWithStrokes(question)) {
    resources.strokes[symbol] = presentStrokes(library, symbol);
  }

  const showsComponentNames = question.kind === 'tiles' && question.showsComponentNames;

  if (showsComponentNames) {
    for (const tile of question.tiles) {
      resources.componentNames[tile] = library.getComponentName(tile);
    }
  }

  return resources;
}
