/**
 * Watches sessions from outside and notes every question whose answer was never shown. It keeps its
 * own record from the cards that appeared, so a mistake in the engine's record cannot hide here.
 */
import { getDisplayedReadings, type ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { isKanji, readingStem, toHiragana } from '../../engine/core/kana.ts';
import type { Question } from '../../engine/questions/types.ts';
import type { SessionStep } from '../../engine/training/Session.ts';

export class ShownMaterial {
  readonly violations: string[] = [];
  askedCount = 0;
  private readonly library: ContentLibrary;
  private readonly symbols = new Set<string>();
  private readonly words = new Set<string>();

  constructor(library: ContentLibrary) {
    this.library = library;
  }

  check(step: SessionStep): void {
    if (step.kind === 'introduction') {
      this.symbols.add(step.character.symbol);
    } else if (step.kind === 'word-introduction') {
      this.words.add(step.word.text);
    } else if (step.kind === 'question') {
      this.askedCount += 1;
      const missing = this.listMissing(step.question);

      if (missing.length > 0) {
        this.violations.push(`${step.exercise.id} about ${step.question.symbol}: ${missing.join(', ')}`);
      }
    }
  }

  private listMissing(question: Question): string[] {
    const askedSymbols = question.isAboutEverydayWord ? [] : [question.symbol];
    const symbols = [...askedSymbols, ...listAnswerSymbols(question)].filter(symbol => !this.symbols.has(symbol));
    // A word board uses the same pairing protocol as a character board. Check every
    // dictionary key against actual word cards, not the unrelated set of seen glyphs.
    const targets = question.kind === 'pairing' && question.wordSkill
      ? question.pairs.map(pair => pair.id) : question.wordText ? [question.wordText] : [];
    const words = targets.filter(text => !this.words.has(text));

    return [...symbols.map(symbol => `character ${symbol}`), ...words.map(text => `word ${text}`), ...this.listMissingSprintWords(question), ...this.listUnseenReadings(question)];
  }

  /** Any word is accepted, so it is enough that the learner has been shown as many as are asked for. */
  private listMissingSprintWords(question: Question): string[] {
    if (question.kind !== 'word-sprint') {
      return [];
    }

    const shownCount = question.acceptedWords.filter(({ text }) => this.words.has(text)).length;

    return shownCount < question.goalCount ? [`only ${shownCount} of ${question.goalCount} words`] : [];
  }

  /** A reading to type or to choose must be on the card of the character or of one of its shown words. */
  private listUnseenReadings(question: Question): string[] {
    const asksForReading = question.skill === 'onyomi' || question.skill === 'kunyomi';

    if (!asksForReading || (question.kind !== 'choice' && question.kind !== 'typing')) {
      return [];
    }

    const character = this.library.get(question.symbol);
    const { on, kun } = getDisplayedReadings(character);
    const cardReadings = [on, kun].flatMap(reading => reading ? [reading, readingStem(reading), reading.replace('.', '')] : []);
    const wordReadings = [...this.words].flatMap(text => {
      const word = this.library.getWord(text);
      const own = word.kanjiReadings[question.symbol]?.reading;

      return own ? [word.reading, own, readingStem(own), own.replace('.', '')] : [];
    });
    const shownReadings = new Set([...cardReadings, ...wordReadings].map(toHiragana));
    const isReading = /^[\u3040-\u30ff.]+$/u.test(question.solution);

    const solution = toHiragana(question.solution);
    // In a sentence the word may be inflected: だして is read with the だ that the card of 出す showed.
    const isInflected = 'prompt' in question && question.prompt.kind === 'sentence';
    const isShown = isInflected ? [...shownReadings].some(reading => solution.startsWith(reading)) : shownReadings.has(solution);

    return isReading && !isShown ? [`reading ${question.solution}`] : [];
  }
}

function listAnswerSymbols(question: Question): string[] {
  switch (question.kind) {
    case 'choice': return question.options.filter(option => option.value === question.solution).flatMap(option => option.symbol ?? []);
    case 'selection': return question.solutions;
    case 'passage': return question.goals.map(goal => goal.symbol);
    case 'pairing': return question.wordSkill ? [] : question.pairs.map(pair => pair.symbol);
    case 'word-drawing': return question.parts.filter(part => part.isDrawn).map(part => part.text).filter(isKanji);
    default: return [];
  }
}
