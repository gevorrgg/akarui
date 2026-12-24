import type { KanjiPart } from '../../engine/content/types.ts';

/** A group or stroke in a KanjiVG drawing. */
interface DrawingGroup {
  element: string;
  isSplitPart: boolean;
  phonetic: string;
  strokeIndexes: number[];
  children: DrawingGroup[];
  hasLooseStrokes: boolean;
}

export interface CharacterDrawing {
  strokePaths: string[];
  components: string[];
  parts: KanjiPart[];
  phoneticComponent: string;
}

export function getDrawingFileName(symbol: string): string {
  const codePoint = symbol.codePointAt(0)!.toString(16).padStart(5, '0');

  return `${codePoint}.svg`;
}

function readAttribute(tag: string, name: string): string {
  const match = tag.match(new RegExp(`${name}="([^"]*)"`));

  return match ? match[1] : '';
}

/** One decimal is well below what the eye or the stroke matcher can notice. */
function compactPath(path: string): string {
  const withShortNumbers = path.replace(/\d+\.\d+/g, number => {
    return String(Number(Number(number).toFixed(1)));
  });
  const withoutSpacesAroundCommands = withShortNumbers.trim().replace(/\s*([A-Za-z,])\s*/g, '$1');

  return withoutSpacesAroundCommands.replaceAll(' ', ',');
}

function parseGroups(svg: string): { root: DrawingGroup; strokePaths: string[] } {
  const strokePaths: string[] = [];
  const strokeSection = svg.slice(svg.indexOf('kvg:StrokePaths'), svg.indexOf('kvg:StrokeNumbers'));
  const root = createGroup('');
  const openGroups = [root];

  for (const [tag] of strokeSection.matchAll(/<g\b[^>]*>|<\/g>|<path\b[^>]*>/g)) {
    const currentGroup = openGroups[openGroups.length - 1];

    if (tag.startsWith('</g')) {
      openGroups.pop();

      if (openGroups.length === 0) {
        break;
      }

      continue;
    }

    if (tag.startsWith('<path')) {
      const strokeIndex = strokePaths.length;
      strokePaths.push(compactPath(readAttribute(tag, ' d')));
      currentGroup.hasLooseStrokes = true;
      openGroups.forEach(group => group.strokeIndexes.push(strokeIndex));
      continue;
    }

    const group = createGroup(tag);
    currentGroup.children.push(group);
    openGroups.push(group);
  }

  return { root: root.children[0], strokePaths };
}

function createGroup(tag: string): DrawingGroup {
  return {
    element: readAttribute(tag, 'kvg:element'),
    isSplitPart: readAttribute(tag, 'kvg:part') !== '',
    phonetic: readAttribute(tag, 'kvg:phon'),
    strokeIndexes: [],
    children: [],
    hasLooseStrokes: false,
  };
}

/** Finds the first level at which the kanji divides into named components covering every stroke. */
function findParts(group: DrawingGroup): KanjiPart[] | null {
  if (group.hasLooseStrokes) {
    return null;
  }

  const isOnlyAWrapper = group.children.length === 1;

  if (isOnlyAWrapper) {
    return findParts(group.children[0]);
  }

  const parts: KanjiPart[] = [];

  for (const child of group.children) {
    if (!child.element) {
      const nestedParts = findParts(child);

      if (!nestedParts) {
        return null;
      }

      parts.push(...nestedParts);
      continue;
    }

    // Some components are drawn in two goes (the 二 in 五); their pieces share one entry.
    const earlierPiece = child.isSplitPart && parts.find(part => part.component === child.element);

    if (earlierPiece) {
      earlierPiece.strokeIndexes.push(...child.strokeIndexes);
    } else {
      parts.push({ component: child.element, strokeIndexes: [...child.strokeIndexes] });
    }
  }

  return parts.length > 0 ? parts : null;
}

function isSingleDisplayableCharacter(element: string): boolean {
  return element.length === 1;
}

function listGroups(group: DrawingGroup): DrawingGroup[] {
  return [...group.children.flatMap(listGroups), group];
}

export function readDrawing(symbol: string, svg: string): CharacterDrawing {
  const { root, strokePaths } = parseGroups(svg);
  const groups = listGroups(root);

  const elementNames = groups.map(group => group.element);
  const components = elementNames.filter(element => {
    return isSingleDisplayableCharacter(element) && element !== symbol;
  });

  const foundParts = findParts(root) ?? [];
  const coveredStrokeCount = foundParts.flatMap(part => part.strokeIndexes).length;
  const areAllDisplayable = foundParts.every(part => isSingleDisplayableCharacter(part.component));
  const isRealDivision = foundParts.length > 1 && coveredStrokeCount === strokePaths.length && areAllDisplayable;

  for (const part of foundParts) {
    part.strokeIndexes.sort((first, second) => first - second);
  }

  const phonetic = groups.map(group => group.phonetic).find(name => name !== '') ?? '';
  const isUsablePhonetic = isSingleDisplayableCharacter(phonetic) && phonetic !== symbol;

  return {
    strokePaths,
    components: [...new Set(components)],
    parts: isRealDivision ? foundParts : [],
    phoneticComponent: isUsablePhonetic ? phonetic : '',
  };
}
