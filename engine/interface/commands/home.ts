import { sharedTopic } from '../../training/topicTurn.ts';
/** Opening the engine with the saved progress, and the home page. */
import { courseTitle } from '../../training/coursePlacement.ts';
import { isWordKnown } from '../../training/learningPlan.ts';
import type { BreakdownsFile, EverydayWordsFile, IndexFile, KanaFile, Script, PicturesFile } from '../../content/types.ts';
import { formatDuration } from '../../core/dates.ts';
import { Learner } from '../../core/Learner.ts';
import { suggestIdentity } from '../../core/identity.ts';
import {
  completeCharacterProgress, completeGeneralData, completeWordProgress, createGeneralData, DATA_VERSION, type CharacterProgress,
  type SavedGeneralData, type WordProgress,
} from '../../core/learnerData.ts';
import { startKanaCourse } from '../../core/settings.ts';
import { advanceStudyRoute } from '../../training/studyRoute.ts';
import { courseFocus } from './homePreview.ts';
import { practiceMenu } from './quickPractice.ts';
import { homeLesson } from './decks.ts';
import { describeActivitySquares, describeStreak } from '../activity.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { EngineFailure, PROTOCOL_VERSION, type EngineRequest } from '../protocol.ts';
import { ALL_SCRIPTS, readArray } from '../requests.ts';
import { capitalize, describeWork } from '../wording.ts';

const HOME_WEEK_COUNT = 18;

export function createHomeCommands(context: EngineContext): CommandTable {
  return {
    'engine.describe': () => ({ protocolVersion: PROTOCOL_VERSION, dataVersion: DATA_VERSION }),
    open: request => open(context, request),
    'audio.set': request => setAudio(context, request),
    home: () => describeHome(context),
    'kana.mark-known': request => markKanaAsKnown(context, request),
  };
}

function open(context: EngineContext, request: EngineRequest): unknown {
  context.stopEverythingRunning();
  const savedCharacters = readArray<CharacterProgress>(request, 'characters');
  const savedWords = readArray<WordProgress>(request, 'words');
  const savedGeneral = (request.general ?? null) as SavedGeneralData | null;
  context.hasAudio = request.hasAudio === true;

  const kana = context.readContentFile<KanaFile>('kana.json');
  const index = context.readContentFile<IndexFile>('index.json');
  const everydayWords = context.readContentFile<EverydayWordsFile>('kana-words.json');
  const pictures = context.readContentFile<PicturesFile>('pictures.json');
  const breakdowns = context.readContentFile<BreakdownsFile>('breakdowns.json');
  context.library.addBasics(kana, index, everydayWords, pictures, breakdowns);

  const general = savedGeneral ? completeGeneralData(savedGeneral) : createGeneralData();
  const needsIdentity = !general.identity;
  general.identity ??= suggestIdentity(context.now);
  // A missing general row alone is not proof of a new learner. Only check the review
  // history when the other tables are empty, never on an ordinary launch.
  const isEmptyStore = savedGeneral === null && savedCharacters.length === 0 && savedWords.length === 0
    && context.storage.loadReviewsNow().length === 0;
  if (isEmptyStore) {
    general.settings.study = startKanaCourse({ ...general.settings.study, kanaGroups: ['basic', 'voiced', 'combined'] });
  }

  const characters = new Map(savedCharacters.map(progress => [progress.symbol, completeCharacterProgress(progress)]));
  const words = new Map(savedWords.map(progress => [progress.text, completeWordProgress(progress)]));
  context.learner = new Learner(context.storage, { characters, words, general });

  // A first start, or data from an earlier version: save it in its current form.
  const isFirstStart = savedGeneral === null;
  const isFromEarlierVersion = savedGeneral !== null && savedGeneral.version !== DATA_VERSION;

  if (isFirstStart || isFromEarlierVersion || needsIdentity) {
    context.storage.saveGeneralData(general);
  }

  advanceStudyRoute(context.learner);
  context.ensureStudyLevelsLoaded();

  return describeHome(context);
}

function setAudio(context: EngineContext, request: EngineRequest): unknown {
  context.hasAudio = request.hasAudio === true;

  return null;
}

export function describeHome(context: EngineContext, learner = context.requireLearner()): unknown {
  const { now } = context;
  const { script, questionsPerDay, followsKanaCourse } = learner.settings.study;
  const profile = learner.activeProfile;
  const { work, plan, nextSymbol, pause } = courseFocus(context, learner);
  const { turn } = plan;
  const topic = turn?.lesson && sharedTopic(turn.lesson);
  const membership = topic?.texts ?? turn?.lesson?.texts;
  const quickPracticeLibrary = practiceMenu(context, learner);
  const dueCount = work.dueSymbols.length + work.dueEverydayWords.length;
  const today = learner.getDay(now);
  const hasReachedLimit = today.answerCount >= questionsPerDay;
  const isReviewOnly = profile.source === 'known' || profile.source === 'missed';
  const sessionNew = plan.symbols.length;
  const questions = plan.questionCount;
  const newLabel = plan.wordCount ? plan.wordCount + (plan.wordCount === 1 ? ' new word' : ' new words') : sessionNew + ' new';
  const reviews = turn?.reviews ?? Math.min(plan.reviewSymbols.length || dueCount, questions);
  const secondsPerAnswer = today.activeMilliseconds && today.answerCount
    ? Math.min(45, Math.max(4, today.activeMilliseconds / today.answerCount / 1000)) : 9;
  const minutes = Math.max(1, Math.round((questions * secondsPerAnswer + sessionNew * 36 + plan.wordCount * (8 + secondsPerAnswer)) / 60));
  const lesson = turn ? undefined : homeLesson(context, nextSymbol, script, learner);
  if (lesson && !questions && pause) lesson.lessonName = 'Next: ' + lesson.lessonName;
  if (lesson && script !== 'kanji' && sessionNew) lesson.lessonPreview = plan.symbols.join(' ');
  const reviewLabel = reviews + (reviews === 1 ? ' review' : ' reviews');
  const sessionText = questions
    ? [sessionNew || plan.wordCount ? newLabel : '', reviews ? reviewLabel : '', '~' + minutes + ' min', pause].filter(Boolean).join(' · ')
    : pause || (plan.practiceOnly ? 'All caught up. Extra practice is optional.' : 'No matching practice right now.');

  return {
    script,
    ...(turn ? {
      nextWordId: 'word:' + nextSymbol,
      lessonId: topic?.id ?? turn.lesson?.id,
      lessonName: turn.lesson ? 'Words · ' + (topic?.name ?? courseTitle(turn.lesson)) : 'Words · Review',
      lessonPreview: (turn.newCount ? turn.texts.slice(0, turn.newCount) : turn.texts.slice(0, 5)).join(' '),
      lessonProgress: membership ? membership.filter(text => learner.isWordShown(text) && isWordKnown(learner.getWordProgress(text)!)).length / membership.length : 0,
    } : lesson),
    practiceOnly: plan.practiceOnly,
    canStartSession: questions > 0 || plan.practiceOnly,
    sessionText,
    goalProgress: Math.min(1, today.answerCount / Math.max(1, questionsPerDay)),
    goalText: today.answerCount + ' / ' + questionsPerDay + ' questions',
    streakText: describeStreak(learner.days, now),
    quickPractice: quickPracticeLibrary.pinned,
    quickPracticeLibrary,
    scripts: [...ALL_SCRIPTS, 'words'].map(value => ({ value, label: capitalize(value) })),
    nextSymbol,
    dueCount: turn?.reviews ?? dueCount,
    newCount: turn?.newCount ?? sessionNew,
    workText: !questions ? sessionText : turn ? newLabel + ' · ' + reviewLabel
      : describeWork(dueCount, sessionNew, isReviewOnly),
    profile: { id: profile.id, name: profile.name, description: profile.description },
    hasReachedLimit,
    limitText: describeLimit(hasReachedLimit, questionsPerDay),
    today: {
      answerCount: today.answerCount,
      learnedCount: today.learnedCount,
      activeMilliseconds: today.activeMilliseconds,
      text: `Today: ${formatDuration(today.activeMilliseconds)} · ${today.answerCount} answers · ${today.learnedCount} learned`,
    },
    activity: describeActivitySquares(learner.days, now, HOME_WEEK_COUNT),
    hasStarted: learner.introducedSymbols.length > 0,
    automaticRoute: followsKanaCourse === true && script !== 'kanji' ? {
      description: script === 'hiragana' ? 'Automatic: Hiragana → Katakana → Kanji' : 'Automatic: Katakana → Kanji',
    } : null,
    kanaToConfirm: describeKanaToConfirm(context, learner, script),
  };
}

/** Confirming familiarity is different from selecting a new script: it grants credit. */
function describeKanaToConfirm(context: EngineContext, learner: Learner, script: Script): unknown {

  if (script === 'kanji' || context.library.getKana(script).every(({ symbol }) => learner.getProgress(symbol)?.learnedAt != null)) {
    return null;
  }

  return {
    script,
    buttonLabel: `I already know ${script}`,
    title: `Mark all ${script} as known?`,
    question: 'Study will move on to the next stage. What you have practised so far stays as it is.',
    confirmLabel: 'Mark as known',
  };
}

function markKanaAsKnown(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const { script } = request;

  if (script !== 'hiragana' && script !== 'katakana') {
    throw new EngineFailure('invalid-request', 'Only hiragana or katakana can be marked as known as a whole.');
  }

  for (const character of context.library.getKana(script)) {
    learner.markMissingSkillsAsKnown(character.symbol, context.library.getSkills(character), context.now);
  }

  advanceStudyRoute(learner, script);
  return describeHome(context);
}

function describeLimit(hasReachedLimit: boolean, questionsPerDay: number): string {
  if (!hasReachedLimit) {
    return '';
  }

  return `Daily goal reached: ${questionsPerDay} questions. You can still practise.`;
}
