/** Matched, reproducible course simulations. Pass a checkout root to test an older engine. */
import { pathToFileURL } from 'node:url';
import { existsSync, readFileSync } from 'node:fs';
import { listSpellingSymbols } from '../../engine/training/wordSymbols.ts';
import { DAY, HumanMemory, PEOPLE } from './HumanMemory.ts';
import { answerQuestion, createLearner, getSeconds, listTopicsOnCard, loadEngine } from './studyDays.ts';

const root = process.argv[2] ?? '.';
const engine = await loadEngine(root);
const { library } = engine;
const loadModule = (name: string) => import(pathToFileURL(root + '/engine/training/' + name + '.ts').href);
const { advanceStudyRoute } = await loadModule('studyRoute');
// Compare both policies against the same catalogue and spelling requirements.
const dictionary = JSON.parse(readFileSync(new URL('../../public/content/word-index.json', import.meta.url), 'utf8')) as string[][];
const { isDue } = await import(pathToFileURL(root + '/engine/core/memory.ts').href);
const course = existsSync(root + '/engine/training/automaticCourse.ts') ? await loadModule('automaticCourse') : undefined;
const startTime = new Date(2026, 0, 5, 18).getTime();
const profiles = ['new', 'hiragana', 'both', 'known50', 'known500', ...PEOPLE.map(person => person.name)];
const levels = [5, 4, 3];
const kanji = levels.flatMap(level => library.getSymbolsOfLevel(level));
const hiragana = library.getKana('hiragana').map(({ symbol }: { symbol: string }) => symbol);
const katakana = library.getKana('katakana').map(({ symbol }: { symbol: string }) => symbol);
const prerequisites = new Map<string, string[]>();
function signs(text: string): string[] {
  if (!prerequisites.has(text)) prerequisites.set(text, listSpellingSymbols(library, text));
  return prerequisites.get(text)!;
}

/** New, hiragana and both use the automatic course. Ability-only comparisons start at kanji. */
function run(name: string, seed: number) {
  const person = PEOPLE.find(profile => profile.name === name) ?? PEOPLE[1];
  const random = new engine.RandomSource(seed);
  const human = new HumanMemory(person, new engine.RandomSource(seed + 1000));
  const initial = name === 'new' ? [] : name === 'hiragana' ? hiragana
    : [...hiragana, ...katakana, ...kanji.slice(0, name === 'known500' ? 500 : name === 'known50' ? 50 : 0)];
  const script = name === 'new' ? 'hiragana' : name === 'hiragana' ? 'katakana' : 'kanji';
  const learner = createLearner(engine, { levels, newPerDay: 10, script, followsKanaCourse: script !== 'kanji',
    kanaGroups: ['basic', 'voiced', 'combined'] });
  for (const symbol of initial) {
    learner.markMissingSkillsAsKnown(symbol, library.getSkills(library.get(symbol)), startTime - DAY);
    listTopicsOnCard(symbol).forEach(topic => human.see(topic, startTime));
  }
  const seedSet = new Set(initial);
  const previous = new Set<string>();
  let sessions = 0, firstWord = 0, answers = 0, reviews = 0, correct = 0, elapsed = 0, overdue = 0;
  let unfamiliar = 0, unshown = 0, flagged = '', retiredDay = 0, flagQuestions = 0;
  let wordQueue = 0;
  let firstKanjiDay = 0;
  let firstKatakanaDay = 0;
  let now = startTime;
  const options = { library, learner, random, profile: learner.activeProfile, hasAudio: true, getNow: () => now };

  for (let day = 0; day < 90; day++) {
    const begin = startTime + day * DAY;
    const end = begin + 25 * 60_000;
    const today = new Set<string>();
    now = begin;
    while (now < end) {
      const session = course ? course.createAutomaticSession(options, options.profile.questionCount) : new engine.Session(options);
      sessions++;
      let step = session.getNextStep();
      while (step.kind !== 'end' && now < end) {
        if (step.kind !== 'question') {
          now += 8000;
          if (step.word) {
            if (!firstWord) firstWord = sessions;
            if (!learner.isWordShown(step.word.text) && signs(step.word.text).some(sign => !learner.isIntroduced(sign))) unfamiliar++;
            human.see('word ' + step.word.text, now);
            if (!flagged) {
              flagged = step.word.text;
              learner.setMark('wordRepeatMarks', flagged, true, now);
            }
          } else {
            if (!firstKanjiDay && step.character.script === 'kanji') firstKanjiDay = day + 1;
            if (!firstKatakanaDay && step.character.script === 'katakana') firstKatakanaDay = day + 1;
            listTopicsOnCard(step.character.symbol).forEach(topic => human.see(topic, now));
          }
        } else {
          const { question, exercise } = step;
          const milliseconds = getSeconds(question, exercise.answerMode) * 1000;
          now += milliseconds;
          const result = answerQuestion(engine, human, question, exercise.answerMode === 'recall', now);
          const rating = engine.suggestRating(learner, exercise, result.evaluation, milliseconds);
          session.recordAnswer(step, result.evaluation, rating, milliseconds);
          answers++;
          if (result.isUnseen) unshown++;
          if (!step.introductionCheck) {
            const key = (question.wordText ? 'w:' + question.wordText : 'c:' + question.symbol) + ':' + (question.wordSkill ?? question.skill);
            if (question.wordText === flagged) flagQuestions++;
            if (!step.isRetry && previous.has(key) && !today.has(key)) {
              reviews++;
              if (result.isRight) correct++;
            }
            today.add(key);
            if (flagged && !retiredDay && !learner.isDifficultWord(flagged)) retiredDay = day + 1;
          }
        }
        step = session.getNextStep();
      }
      advanceStudyRoute(learner);
      if (!session.results.length) break;
      const work = engine.getTodaysWork(library, learner, now, true);
      if (!work.dueSymbols.length && !work.dueEverydayWords.length && !work.newSymbols.length
        && !course?.hasPendingWordWork(options)) break;
    }
    for (const key of today) previous.add(key);
    const work = engine.getTodaysWork(library, learner, now, true);
    if (day >= 85) {
      overdue += (work.dueSymbols.length + work.dueEverydayWords.length) / 5;
      // Some character rows also schedule vocabulary, so don't sum the two queues.
      for (const text of learner.shownWordTexts) {
        const progress = learner.getWordProgress(text);
        const policy = learner.getReviewPolicy(signs(text), text);
        const due = ['meaning', 'reading', 'listening', 'writing', 'recall'].some(skill =>
          progress[skill] && isDue(progress[skill], policy, now));
        if (due) wordQueue += 1 / 5;
      }
    }
    elapsed += now - begin;
  }
  const end = startTime + 90 * DAY;
  const spellings: string[] = learner.shownWordTexts;
  const learned = (symbol: string) => learner.getProgress(symbol)?.learnedAt != null;
  const readable = dictionary.filter(([text]) => signs(text).every(learned)).length;
  const fraction = (pattern: RegExp) => spellings.filter(text => pattern.test(text)).length * 100 / Math.max(1, spellings.length);
  const remembered = human.listKnown('meaning ', end).filter(topic => !seedSet.has(topic.slice(8))).length;
  return { profile: name, seed, sessions, firstWord, met: learner.introducedSymbols.length - seedSet.size,
    remembered, words: spellings.length, recalled: human.countKnown('word ', end), readings: human.countKnown('reading ', end),
    readable, questions: answers / 90, minutes: elapsed / 5_400_000, reviews, retention: 100 * correct / Math.max(1, reviews), overdue,
    compounds: fraction(/^[一-鿿々]{2,}$/u), endings: fraction(/^[一-鿿].*[ぁ-ゖ]$/u), kana: fraction(/^(?!(?:あい|いえ|うえ|あお)$)[ぁ-ゖァ-ヺー]+$/u),
    unfamiliar, unshown, retiredDay, flagQuestions, wordQueue, firstKatakanaDay, firstKanjiDay };
}

for (const name of profiles.filter(profile => !process.argv[3] || profile === process.argv[3])) {
  for (const seed of [1, 2, 3]) console.log(JSON.stringify(run(name, seed)));
}
