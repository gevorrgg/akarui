/**
 * What every command of the engine shares: the content library, the learner, the running session
 * and drawing, and the time of the request being handled. Commands read and change it; the engine
 * itself only dispatches requests to them.
 */
import { ALL_LEVELS, ContentLibrary, getLevelFileName } from '../content/ContentLibrary.ts';
import type { Character, KanjiLevel, KanjiLevelFile } from '../content/types.ts';
import type { Learner } from '../core/Learner.ts';
import type { ReviewRecord } from '../core/learnerData.ts';
import type { DrawingJudge, DrawingMode } from '../questions/drawingJudge.ts';
import type { Answer, Evaluation } from '../questions/types.ts';
import type { Exam, ExamPlan } from '../training/Exam.ts';
import type { QuestionStep, Session, SessionStep } from '../training/Session.ts';
import { listChosenSymbols } from '../training/studyList.ts';
import { EngineFailure, type EngineHost, type EngineRequest } from './protocol.ts';
import { RecordingStorage } from './RecordingStorage.ts';

export type CommandHandler = (request: EngineRequest) => unknown;

/** The commands one part of the engine answers, by name. */
export type CommandTable = Record<string, CommandHandler>;

export interface JudgedAnswer {
  answer: Answer;
  evaluation: Evaluation;
  milliseconds: number;
  hasGivenUp: boolean;
}

export type PracticeFlow = Pick<Session, 'script' | 'progress' | 'pendingIntroductions' | 'getNextStep' | 'recordAnswer' | 'dismissGradedQuestion' | 'markWordAsKnown'
  | 'markAsKnown' | 'results' | 'introducedCharacters' | 'introducedWords' | 'isKanaLessonBlockedByLimit'>;

export interface RunningSession {
  session: PracticeFlow | Exam;
  /** Confirmed cards, introduction checks and questions marked known are visible but ungraded. */
  completedUngradedSteps: number;
  markedKnownCount: number;
  startedAt: number;
  isQuick: boolean;
  emptyText?: string;
  automatic: boolean;
  learnedBefore: Set<string>;
  step: SessionStep;
  judged: JudgedAnswer | null;
}

export interface RunningDrawing {
  judge: DrawingJudge;
  mode: DrawingMode;
  allowsHints: boolean;
}

export class EngineContext {
  readonly library: ContentLibrary;
  readonly storage: RecordingStorage;
  learner: Learner | null = null;
  hasAudio = false;
  now = 0;
  running: RunningSession | null = null;
  /** Valid only until the host either rolls back a failed mark write or sends its next command. */
  undoMark?: () => void;
  /** An editing transaction may fail after the engine has returned a new profile. */
  undoIdentity?: () => void;
  lastExam: { plan: ExamPlan; missed: string[]; missedWords?: string[] } | null = null;
  /** A correction launched from the summary must still work if a flag was removed during feedback. */
  lastMissedWords = new Set<string>();
  drawing: RunningDrawing | null = null;
  private readonly host: EngineHost;

  constructor(host: EngineHost) {
    this.host = host;
    this.library = new ContentLibrary(
      () => Promise.reject(new Error('The engine reads content through its host.')),
      file => this.readContentFile(file),
    );
    this.storage = new RecordingStorage(() => this.readSavedReviews());
  }

  requireLearner(): Learner {
    if (!this.learner) {
      throw new EngineFailure('not-open', 'Send "open" with the saved progress first.');
    }

    return this.learner;
  }

  requireSession(): RunningSession {
    if (!this.running) {
      throw new EngineFailure('no-session', 'There is no session. Send "session.start" first.');
    }

    return this.running;
  }

  requireQuestionStep(running: RunningSession): QuestionStep {
    if (running.step.kind !== 'question') {
      throw new EngineFailure('invalid-request', 'There is no question waiting for an answer.');
    }

    return running.step;
  }

  requireDrawing(): RunningDrawing {
    if (!this.drawing) {
      throw new EngineFailure('invalid-request', 'There is no drawing. Send "drawing.start" first.');
    }

    return this.drawing;
  }

  /** Forgets the running session and drawing, as when progress is replaced. */
  stopEverythingRunning(): void {
    this.running = null;
    this.lastExam = null;
    this.lastMissedWords.clear();
    this.drawing = null;
  }

  // Content

  readContentFile<File>(fileName: string): File {
    const text = this.host.readContent(fileName);

    return JSON.parse(text) as File;
  }

  private readSavedReviews(): ReviewRecord[] {
    const text = this.host.readReviews();

    return JSON.parse(text) as ReviewRecord[];
  }

  ensureLevelsLoaded(levels: KanjiLevel[]): void {
    for (const level of levels) {
      if (this.library.isLevelLoaded(level)) {
        continue;
      }

      const levelFile = this.readContentFile<KanjiLevelFile>(getLevelFileName(level));
      this.library.addLevel(level, levelFile);
    }
  }

  /** The levels the learner studies and those of the kanji they chose, and the next harder one: 火 is N5, but its everyday word 火力 needs an N4 kanji. */
  ensureStudyLevelsLoaded(levels = this.requireLearner().settings.study.levels, learner = this.requireLearner()): void {
    // A manually known character can unlock a word even outside the selected levels.
    // Loading it here keeps the Learn preview independent of previous Cards visits.
    this.ensureSymbolsLoaded([...listChosenSymbols(learner), ...learner.introducedSymbols]);

    if (levels.length === 0) {
      return;
    }

    const hardestPosition = Math.max(...levels.map(level => ALL_LEVELS.indexOf(level)));

    this.ensureLevelsLoaded([...levels, ...ALL_LEVELS.slice(hardestPosition + 1, hardestPosition + 2)]);
  }

  /** Loads the level of every symbol, so that any character can be shown. */
  ensureSymbolsLoaded(symbols: Iterable<string>): void {
    const levels = new Set<KanjiLevel>();

    for (const symbol of symbols) {
      const level = this.library.getLevel(symbol);

      if (level !== undefined) {
        levels.add(level);
      }
    }

    this.ensureLevelsLoaded([...levels]);
  }

  findCharacter(symbol: string): Character {
    this.ensureSymbolsLoaded([symbol]);
    const character = this.library.find(symbol);

    if (!character) {
      throw new EngineFailure('invalid-request', `"${symbol}" is not in the study material.`);
    }

    return character;
  }
}
