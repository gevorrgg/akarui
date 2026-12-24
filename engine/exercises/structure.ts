import type { Character } from '../content/types.ts';
import type { AnswerOption } from '../questions/types.ts';
import { chooseOtherCharacters, FEWEST_WRONG_OPTIONS, getWrongOptionCount } from './distractors.ts';
import { createCharacterOption, describeMeaning } from './options.ts';
import { getMainSound } from './readings.ts';
import { KANJI_ONLY, type Exercise, type ExerciseContext } from './types.ts';

/** The shape a radical takes inside a kanji. */
const RADICAL_VARIANTS: Record<string, string> = {
  人: '亻', 水: '氵', 手: '扌', 心: '忄', 火: '灬', 刀: '刂', 犬: '犭', 艸: '艹', 辵: '⻌', 示: '礻',
  衣: '衤', 阜: '阝', 邑: '阝', 攴: '攵', 网: '罒', 肉: '月', 老: '耂', 玉: '王',
};

function hasName(context: ExerciseContext, component: string): boolean {
  return context.library.getComponentName(component) !== '';
}

function createComponentOption(context: ExerciseContext, component: string): AnswerOption {
  const name = context.library.getComponentName(component);

  return { value: component, label: component, explanation: name, style: 'character' };
}

/** Components of similar kanji that this one does not contain. */
function chooseOtherComponents(context: ExerciseContext, character: Character, count: number): string[] {
  const { library, random } = context;
  const lookAlikes = character.similar.flatMap(symbol => library.find(symbol) ?? []);
  const peers = random.shuffle(library.getPeers(character)).slice(0, 60);
  const ownComponents = new Set([...character.components, character.radical, RADICAL_VARIANTS[character.radical]]);

  const components = [...lookAlikes, ...peers].flatMap(kanji => kanji.parts.map(part => part.component));
  const otherComponents = new Set(components.filter(component => {
    return !ownComponents.has(component) && hasName(context, component);
  }));

  return [...otherComponents].slice(0, count);
}

function getShownRadical(character: Character): string | undefined {
  const { radical, components } = character;

  return [radical, RADICAL_VARIANTS[radical]].find(form => components.includes(form));
}

function containsComponent(character: Character, component: string): boolean {
  const { symbol, components, radical } = character;
  const standardForm = Object.keys(RADICAL_VARIANTS).find(form => RADICAL_VARIANTS[form] === component);
  const equivalentForms = [component, standardForm].filter(form => form !== undefined);

  return equivalentForms.some(form => form === symbol || form === radical || components.includes(form));
}

export const structureExercises: Exercise[] = [
  {
    id: 'radical',
    name: 'Name the radical',
    category: 'structure',
    description: 'Pick the radical under which the kanji is filed in a dictionary.',
    trains: 'Seeing the part that carries the theme',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 3,
    evidence: 0.5,
    targetSkills: ['recognition'],
    generate(context, character, { skill, difficulty }) {
      const radical = getShownRadical(character);
      const isRadicalItself = character.radical === character.symbol;

      if (!radical || isRadicalItself || !hasName(context, radical)) {
        return null;
      }

      const otherOwnParts = character.parts
        .map(part => part.component)
        .filter(component => ![radical, character.radical].includes(component) && hasName(context, component));
      const otherComponents = chooseOtherComponents(context, character, 5);
      const candidates = [...new Set([...otherOwnParts.slice(0, 2), ...otherComponents])];
      const wrongComponents = candidates.slice(0, getWrongOptionCount(difficulty));

      if (wrongComponents.length < FEWEST_WRONG_OPTIONS) {
        return null;
      }

      const components = context.random.shuffle([radical, ...wrongComponents]);

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'Which part is the radical?',
        prompt: { kind: 'card', symbol: character.symbol, askedRow: null, showsRows: false },
        options: components.map(component => createComponentOption(context, component)),
        solution: radical,
        layout: 'list',
        speech: getMainSound(context, character),
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'missing-part',
    name: 'The missing piece',
    category: 'structure',
    description: 'One component is erased. Choose the piece that completes the kanji.',
    trains: 'Remembering how a kanji is put together',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 2,
    evidence: 0.65,
    targetSkills: ['recognition'],
    supportingSkills: { writing: 0.15 },
    generate(context, character, { skill, difficulty }) {
      const namedParts = character.parts.filter(part => hasName(context, part.component));
      const wrongComponents = chooseOtherComponents(context, character, getWrongOptionCount(difficulty));

      if (namedParts.length === 0 || wrongComponents.length < FEWEST_WRONG_OPTIONS) {
        return null;
      }

      const { component: missingComponent, strokeIndexes } = context.random.pick(namedParts);
      const components = context.random.shuffle([missingComponent, ...wrongComponents]);

      return {
        kind: 'choice',
        symbol: character.symbol,
        skill,
        instruction: 'Which piece is missing?',
        prompt: {
          kind: 'partial-kanji',
          symbol: character.symbol,
          hiddenStrokes: strokeIndexes,
          note: describeMeaning(character.meanings),
        },
        options: components.map(component => createComponentOption(context, component)),
        solution: missingComponent,
        layout: 'list',
        speech: getMainSound(context, character),
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'assemble',
    name: 'Assemble the kanji',
    category: 'structure',
    description: 'From the meaning alone, collect the components that make up the kanji.',
    trains: 'Recalling structure without drawing it',
    scripts: KANJI_ONLY,
    answerMode: 'recall',
    cognitiveLoad: 3,
    evidence: 0.8,
    targetSkills: ['recognition'],
    supportingSkills: { writing: 0.25, meaning: 0.25 },
    generate(context, character, { skill, difficulty }) {
      const components = character.parts.map(part => part.component);
      const isSuitableSize = components.length >= 2 && components.length <= 4;
      const allHaveNames = components.every(component => hasName(context, component));

      if (!isSuitableSize || !allHaveNames) {
        return null;
      }

      const extraComponents = chooseOtherComponents(context, character, difficulty < 0.4 ? 3 : 5);

      if (extraComponents.length < 3) {
        return null;
      }

      return {
        kind: 'tiles',
        symbol: character.symbol,
        skill,
        instruction: 'Which components make this kanji?',
        prompt: { kind: 'text', text: describeMeaning(character.meanings), note: character.onReadings[0] },
        tiles: context.random.shuffle([...components, ...extraComponents]),
        solution: components,
        orderMatters: false,
        showsComponentNames: true,
        speech: getMainSound(context, character),
        opensWithSpeech: true,
      };
    },
  },
  {
    id: 'find-part',
    name: 'Who has this part?',
    category: 'structure',
    description: 'Select every kanji that contains a given component.',
    trains: 'Spotting components inside whole characters',
    scripts: KANJI_ONLY,
    answerMode: 'choosing',
    cognitiveLoad: 2,
    evidence: 0.5,
    targetSkills: ['recognition'],
    generate(context, character, { skill, difficulty }) {
      const { library, random, knownSymbols, levels } = context;
      const hardestLevel = Math.min(...levels);
      const namedComponents = character.parts.map(part => part.component).filter(component => hasName(context, component));

      for (const component of random.shuffle(namedComponents)) {
        const relatives = library.getKanjiWithComponent(component).filter(candidate => {
          const isFamiliar = knownSymbols.has(candidate.symbol) || candidate.level >= hardestLevel;

          return isFamiliar && candidate.symbol !== character.symbol;
        });

        const relativeCount = difficulty < 0.4 ? 2 : 3;
        const matching = [character, ...random.shuffle(relatives).slice(0, relativeCount)];
        const others = chooseOtherCharacters(context, character, 9 - matching.length, difficulty, candidate => {
          return !containsComponent(candidate, component);
        });

        if (matching.length < 2 || others.length < 4) {
          continue;
        }

        return {
          kind: 'selection',
          symbol: character.symbol,
          skill,
          instruction: `Select every kanji containing ${component}.`,
          prompt: {
            kind: 'text',
            text: component,
            isJapanese: true,
            note: `${library.getComponentName(component)} · ${matching.length} to find`,
          },
          options: random.shuffle([...matching, ...others]).map(createCharacterOption),
          solutions: matching.map(({ symbol }) => symbol),
        };
      }

      return null;
    },
  },
];
