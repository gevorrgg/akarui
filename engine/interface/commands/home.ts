/** Opening the engine with the saved progress, and the home page. */
import type { BreakdownsFile, EverydayWordsFile, IndexFile, KanaFile, Script, PicturesFile } from '../../content/types.ts';
import { formatDuration } from '../../core/dates.ts';
import { Learner } from '../../core/Learner.ts';
import {
  completeCharacterProgress, completeGeneralData, completeWordProgress, createGeneralData, DATA_VERSION, type CharacterProgress,
  type SavedGeneralData, type WordProgress,
} from '../../core/learnerData.ts';
import { getTodaysWork } from '../../training/progress.ts';
import { describeActivitySquares } from '../activity.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { EngineFailure, PROTOCOL_VERSION, type EngineRequest } from '../protocol.ts';
import { ALL_SCRIPTS, readArray } from '../requests.ts';
import { capitalize, describeWork } from '../wording.ts';

const HOME_WEEK_COUNT = 18;
const FIRST_SYMBOL_EVER = 'あ';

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
  const characters = new Map(savedCharacters.map(progress => [progress.symbol, completeCharacterProgress(progress)]));
  const words = new Map(savedWords.map(progress => [progress.text, completeWordProgress(progress)]));
  context.learner = new Learner(context.storage, { characters, words, general });

  // A first start, or data from an earlier version: save it in its current form.
  const isFirstStart = savedGeneral === null;
  const isFromEarlierVersion = savedGeneral !== null && savedGeneral.version !== DATA_VERSION;

  if (isFirstStart || isFromEarlierVersion) {
    context.storage.saveGeneralData(general);
  }

  context.ensureStudyLevelsLoaded();

  return describeHome(context);
}

function setAudio(context: EngineContext, request: EngineRequest): unknown {
  context.hasAudio = request.hasAudio === true;

  return null;
}

export function describeHome(context: EngineContext): unknown {
  const learner = context.requireLearner();
  const { now } = context;
  const { script, questionsPerDay } = learner.settings.study;
  const profile = learner.activeProfile;
  const work = getTodaysWork(context.library, learner, now, context.hasAudio);
  const dueCount = work.dueSymbols.length + work.dueEverydayWords.length;
  const today = learner.getDay(now);
  const firstLearnedSymbol = learner.introducedSymbols.find(symbol => context.library.find(symbol)?.script === script);
  const nextSymbol = work.dueSymbols[0] ?? work.newSymbols[0] ?? firstLearnedSymbol ?? FIRST_SYMBOL_EVER;
  const hasReachedLimit = today.answerCount >= questionsPerDay;
  const isReviewOnly = profile.source === 'known' || profile.source === 'missed';
  const newCount = isReviewOnly ? 0 : work.newSymbols.length;

  return {
    script,
    scripts: ALL_SCRIPTS.map(value => ({ value, label: capitalize(value) })),
    nextSymbol,
    dueCount,
    newCount,
    workText: describeWork(dueCount, work.newSymbols.length, isReviewOnly),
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
    kanaToConfirm: describeKanaToConfirm(context, script),
  };
}

/** The offer to skip an alphabet the learner can already read, while some of it is still unseen. */
function describeKanaToConfirm(context: EngineContext, script: Script): unknown {
  const learner = context.requireLearner();

  if (script === 'kanji' || context.library.getKana(script).every(({ symbol }) => learner.isIntroduced(symbol))) {
    return null;
  }

  return {
    script,
    buttonLabel: `I already know ${script}`,
    title: `Mark all ${script} as known?`,
    question: 'They will come back only for review. What you have practised so far stays as it is.',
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

  return describeHome(context);
}

function describeLimit(hasReachedLimit: boolean, questionsPerDay: number): string {
  if (!hasReachedLimit) {
    return '';
  }

  return `You have reached today’s limit of ${questionsPerDay} questions. Resting now helps more than going on.`;
}
