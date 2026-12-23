/** Opening the engine with the saved progress, and the home page. */
import type { IndexFile, KanaFile } from '../../content/types.ts';
import { formatDuration } from '../../core/dates.ts';
import { Learner } from '../../core/Learner.ts';
import {
  completeGeneralData, createGeneralData, DATA_VERSION, type CharacterProgress, type SavedGeneralData,
} from '../../core/learnerData.ts';
import { getTodaysWork } from '../../training/progress.ts';
import { describeActivitySquares } from '../activity.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { PROTOCOL_VERSION, type EngineRequest } from '../protocol.ts';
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
  };
}

function open(context: EngineContext, request: EngineRequest): unknown {
  const savedCharacters = readArray<CharacterProgress>(request, 'characters');
  const savedGeneral = (request.general ?? null) as SavedGeneralData | null;
  context.hasAudio = request.hasAudio === true;

  const kana = context.readContentFile<KanaFile>('kana.json');
  const index = context.readContentFile<IndexFile>('index.json');
  context.library.addBasics(kana, index);

  const general = savedGeneral ? completeGeneralData(savedGeneral) : createGeneralData();
  const characters = new Map(savedCharacters.map(progress => [progress.symbol, progress]));
  context.learner = new Learner(context.storage, { characters, general });

  // A first start, or data from an earlier version: save it in its current form.
  const isFirstStart = savedGeneral === null;
  const isFromEarlierVersion = savedGeneral !== null && savedGeneral.version !== DATA_VERSION;

  if (isFirstStart || isFromEarlierVersion) {
    context.storage.saveGeneralData(general);
  }

  context.ensureLevelsLoaded(general.settings.study.levels);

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
  const work = getTodaysWork(context.library, learner, now);
  const today = learner.getDay(now);
  const nextSymbol = work.dueSymbols[0] ?? work.newSymbols[0] ?? learner.introducedSymbols[0] ?? FIRST_SYMBOL_EVER;
  const hasReachedLimit = today.answerCount >= questionsPerDay;
  const isReviewOnly = profile.source === 'known' || profile.source === 'missed';
  const newCount = isReviewOnly ? 0 : work.newSymbols.length;

  return {
    script,
    scripts: ALL_SCRIPTS.map(value => ({ value, label: capitalize(value) })),
    nextSymbol,
    dueCount: work.dueSymbols.length,
    newCount,
    workText: describeWork(work.dueSymbols.length, work.newSymbols.length, isReviewOnly),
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
  };
}

function describeLimit(hasReachedLimit: boolean, questionsPerDay: number): string {
  if (!hasReachedLimit) {
    return '';
  }

  return `You have reached today’s limit of ${questionsPerDay} questions. Resting now helps more than going on.`;
}
