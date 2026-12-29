/** The material being tested, distinct from its prompt, distractors and generation anchor. */
import type { Question } from '../questions/types.ts';

export type TargetKind = 'character' | 'word';
type QuestionTargets = { kind: TargetKind; text: string } | { kind: TargetKind; texts: string[] };

/** A board has no unambiguous single target, even when only one answer was submitted.
 * A gap, highlighted reading or single drawing tests one character in context. Whole
 * words, even one-kanji words, always have independent memory.
 */
export function questionTargets(question: Question, exerciseId: string, submittedWords: string[] = []): QuestionTargets {
  switch (question.kind) {
    case 'pairing':
      return question.wordText !== undefined
        ? { kind: 'word', texts: question.pairs.map(pair => pair.id) }
        : { kind: 'character', texts: question.pairs.map(pair => pair.symbol) };
    case 'passage': return { kind: 'character', texts: question.goals.map(goal => goal.symbol) };
    case 'selection': return { kind: 'character', texts: question.solutions };
    case 'word-sprint':
      return { kind: 'word', texts: question.acceptedWords.filter(word => submittedWords.includes(word.text)).map(word => word.text) };
  }

  const asksCharacter = question.kind === 'drawing' || exerciseId === 'missing-kanji' || exerciseId === 'reading-in-word';
  return question.wordText !== undefined && !asksCharacter
    ? { kind: 'word', text: question.wordText }
    : { kind: 'character', text: question.symbol };
}
