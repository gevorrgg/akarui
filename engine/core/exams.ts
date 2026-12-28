/** Only completed assessments belong to the permanent record. No FSRS state is stored here. */
export const MAX_EXAM_LENGTH = 10000;
export const EXAM_MODES = ['mixed', 'recognition', 'reading', 'writing', 'listening', 'matching'] as const;
export type ExamMode = typeof EXAM_MODES[number];

export interface ExamPreferences {
  mode: ExamMode;
  /** Zero means all eligible cards, rather than a fixed number of questions. */
  questionCount: number;
}

export interface ExamEntry {
  id: string;
  finishedAt: number;
  key: string;
  category: string;
  mode: ExamMode;
  /** All covers the whole shelf; the actual question count varies with matching boards. */
  coversAll?: boolean;
  questionCount: number;
  rightCount: number;
  missedSymbols: string[];
  missedWords?: string[];
}

export function mergeExamHistory(local: ExamEntry[] = [], other: ExamEntry[] = []): ExamEntry[] {
  const byId = new Map([...local, ...other].map(record => [record.id, record]));
  return [...byId.values()].sort((first, second) => second.finishedAt - first.finishedAt || first.id.localeCompare(second.id));
}
