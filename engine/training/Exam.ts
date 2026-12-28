/** A finite, shuffled assessment. It neither calls the study planner nor writes a review. */
import type { Character } from '../content/types.ts';
import type { ExamEntry, ExamPreferences } from '../core/exams.ts';
import type { RandomSource } from '../core/random.ts';
import type { JudgedAnswer } from '../interface/EngineContext.ts';
import { isPassed } from '../questions/evaluateAnswer.ts';
import type { AnswerByKind, Evaluation, Question } from '../questions/types.ts';
import { choosePairLabels } from './introductionQuestions.ts';
import { canMatchWords, wordExamQuestion } from './wordExam.ts';
import type { PracticeWord } from './practiceWords.ts';
import type { TrainingOptions } from './trainingOptions.ts';
import { examQuestion, type ExamSkill } from './examQuestions.ts';
import type { QuestionStep, SessionStep } from './Session.ts';

type ExamCard = Character | PracticeWord;
interface ExamTask { cards: ExamCard[]; skill: ExamSkill }

export interface ExamPlan extends ExamPreferences {
  wordOptions?: TrainingOptions;
  key: string;
  category: string;
  cards: ExamCard[];
  eligible: ReadonlyMap<ExamSkill, ReadonlySet<ExamCard>>;
}

export interface ExamMistake { wordId?: string; symbol: string; correct: string; answer: string }

/** Test the same label allocation as the renderer, including homophones and synonyms. */
function canMatch(cards: ExamCard[], candidate: ExamCard): boolean {
  if ('word' in candidate) return cards.every(card => 'word' in card && canMatchWords(card, candidate));
  return choosePairLabels([...cards as Character[], candidate]).size === cards.length + 1;
}

/** Each pass deals a shuffled deck without replacement. A board consumes several cards, not one.
 * For All, the board count is the actual number of questions needed for complete coverage. */
function planTasks(plan: ExamPlan, random: RandomSource): ExamTask[] {
  const tasks: ExamTask[] = [];
  const skills = plan.mode === 'mixed' ? [...plan.eligible.keys()] : [plan.mode];
  let upcoming = random.shuffle(skills);
  do {
    const remaining = random.shuffle(plan.cards);
    while (remaining.length && (!plan.questionCount || tasks.length < plan.questionCount)) {
      const card = remaining.pop()!;
      if (!upcoming.length) upcoming = random.shuffle(skills);
      const canUse = (skill: ExamSkill) => plan.eligible.get(skill)?.has(card)
        && (skill !== 'matching' || plan.mode === 'matching' || remaining.some(other => canMatch([card], other)));
      const skill = upcoming.find(candidate => candidate !== tasks.at(-1)?.skill && canUse(candidate))
        ?? upcoming.find(canUse) ?? skills.find(canUse) ?? 'recognition';
      upcoming = upcoming.filter(other => other !== skill);
      const cards = [card];
      if (skill === 'matching') {
        const size = remaining.length === 4 ? 3 : 4;
        for (let index = remaining.length - 1; index >= 0 && cards.length < size; index--) {
          if (canMatch(cards, remaining[index])) {
            cards.push(...remaining.splice(index, 1));
          }
        }
        // A filtered deck may end with a single card, or several indistinguishable labels.
        // Only then reuse a partner: no card can be assessed by matching it to itself.
        if (cards.length === 1) {
          const partner = plan.cards.find(other => canMatch(cards, other));
          if (partner) cards.push(partner);
        }
      }
      tasks.push({ cards, skill });
    }
  } while (tasks.length < plan.questionCount);
  return tasks;
}

function describeMisses(question: Question, judged: JudgedAnswer): ExamMistake[] {
  const { answer, evaluation, hasGivenUp } = judged;
  const symbol = question.wordText ?? question.symbol;
  const skipped = 'No answer';
  if (question.kind === 'pairing') {
    const responses = (answer as AnswerByKind['pairing'] | null)?.mistakenAnswers;
    const missed = evaluation.characterResults.filter(result => !result.score).map(result => result.symbol);
    return question.pairs.filter(pair => hasGivenUp || missed.includes(pair.symbol))
      .map(pair => ({ symbol: pair.symbol, correct: pair.right, answer: hasGivenUp ? skipped : responses?.[pair.id] ?? 'Incorrect match' }));
  }
  if (isPassed(evaluation)) return [];
  if (question.kind === 'choice') {
    const label = (value: unknown) => question.options.find(option => option.value === value)?.label ?? skipped;
    return [{ symbol, correct: label(question.solution), answer: label(answer) }];
  }
  if (question.kind === 'typing') return [{ symbol, correct: question.solution, answer: String(answer || skipped) }];
  return [{ symbol, correct: symbol, answer: hasGivenUp ? skipped : evaluation.note || 'Drawing did not match' }];
}

export class Exam {
  readonly plan: ExamPlan;
  private readonly tasks: ExamTask[];
  private readonly random: RandomSource;
  readonly mistakes: ExamMistake[] = [];
  readonly confusions: Evaluation['confusions'] = [];
  readonly totals = new Map<ExamSkill, { right: number; count: number }>();
  private answered = 0;
  private correct = 0;

  constructor(plan: ExamPlan, random: RandomSource) {
    this.plan = plan;
    this.random = random;
    this.tasks = planTasks(plan, random);
  }

  get progress() {
    return { answeredCount: this.answered, totalCount: this.tasks.length };
  }

  getNextStep(): SessionStep {
    const task = this.tasks[this.answered];
    if (!task) return { kind: 'end' };
    const seen = this.totals.get(task.skill)?.count ?? 0;
    const typed = seen % 2 === 1;
    if (this.plan.wordOptions) {
      return wordExamQuestion({ ...this.plan.wordOptions, random: this.random }, task.cards as PracticeWord[],
        this.plan.cards as PracticeWord[], task.skill, typed);
    }
    return examQuestion({ ...task, cards: task.cards as Character[] }, this.plan.cards as Character[], this.random, typed);
  }

  score(step: QuestionStep, judged: JudgedAnswer): void {
    const { skill } = this.tasks[this.answered];
    const totals = this.totals.get(skill) ?? { right: 0, count: 0 };
    const correct = isPassed(judged.evaluation) ? 1 : 0;
    this.correct += correct;
    this.answered++;
    this.totals.set(skill, { right: totals.right + correct, count: totals.count + 1 });
    const mistakes = describeMisses(step.question, judged);
    if (this.plan.wordOptions) {
      this.mistakes.push(...mistakes.map(miss => ({ ...miss, wordId: 'word:' + miss.symbol })));
      return;
    }
    this.mistakes.push(...mistakes);
    this.confusions.push(...judged.evaluation.confusions);
    if (step.question.kind === 'pairing') {
      const { pairs } = step.question;
      const responses = (judged.answer as AnswerByKind['pairing'] | null)?.mistakenAnswers;
      for (const pair of pairs) {
        const other = pairs.find(candidate => candidate.right === responses?.[pair.id]);
        if (other && other.symbol !== pair.symbol) this.confusions.push({ expected: pair.symbol, given: other.symbol });
      }
    }
  }

  completedAt(finishedAt: number): ExamEntry {
    const { category, key, mode } = this.plan;
    return {
      id: finishedAt + '-' + this.random.integerBelow(2 ** 32), finishedAt, key, category, mode,
      ...(this.plan.questionCount === 0 ? { coversAll: true } : {}),
      questionCount: this.answered, rightCount: this.correct,
      missedSymbols: [...new Set(this.mistakes.filter(mistake => !mistake.wordId).map(mistake => mistake.symbol))],
      ...(this.plan.wordOptions ? { missedWords: [...new Set(this.mistakes.map(mistake => mistake.symbol))] } : {}),
    };
  }
}
