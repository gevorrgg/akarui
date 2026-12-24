/**
 * The Aozora Bunko catalogue (list_person_all_extended_utf8.csv): one row per person and work. A work
 * is taken only when every person on it, translators and editors included, is out of copyright under
 * the strictest rule AKARUI is distributed under (see LICENCE_POLICY below), and only in modern
 * orthography (新字新仮名), which is what learners read.
 */
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { unzipSync } from 'fflate';
import { parseCsvRecords } from './csv.ts';

export const AOZORA_CATALOGUE_URL = 'https://www.aozora.gr.jp/index_pages/list_person_all_extended_utf8.zip';
const CATALOGUE_FILE = 'list_person_all_extended_utf8.csv';

/**
 * Every contributor must have died in or before this year. Works whose people died by 1945 were out
 * of copyright in Japan by 1996, so the United States did not restore them (URAA); and 1945 is far
 * enough back for life + 70 years (the EU and most stores' markets) as well. Aozora Bunko's own flag
 * only says "free in Japan", where the term was life + 50 until 2018, which is not enough on its own
 * for worldwide distribution.
 */
export const LATEST_YEAR_OF_DEATH = 1945;

export const LICENCE_POLICY = [
  'Aozora Bunko marks the work and every person on it as out of copyright (作品著作権フラグ and 人物著作権フラグ: なし).',
  `Every author, translator and editor died in or before ${LATEST_YEAR_OF_DEATH}: public domain in Japan, under life + 70 years, and not restored in the United States.`,
  'Modern orthography only (新字新仮名).',
  'Aozora Bunko permits free use of out-of-copyright files, commercial use included (収録ファイルの取り扱い規準); AKARUI keeps the base edition (底本), input and proofreading credits of every file, and does not present its processed text as an Aozora Bunko file.',
].join(' ');

export interface AozoraPerson {
  id: string;
  name: string;
  nameReading: string;
  role: string;
  born: string;
  died: string;
}

export interface AozoraWork {
  workId: string;
  title: string;
  titleReading: string;
  subtitle: string;
  originalTitle: string;
  firstPublished: string;
  ndc: string;
  orthography: string;
  cardUrl: string;
  textUrl: string;
  textUpdated: string;
  people: AozoraPerson[];
  baseEdition: { title: string; publisher: string; firstEdition: string; parentTitle: string; parentPublisher: string; parentFirstEdition: string };
  inputBy: string;
  proofreadBy: string;
}

export interface CatalogueChoice {
  accepted: AozoraWork[];
  /** How many works were left out for each reason, for the report. */
  rejections: Record<string, number>;
}

function deathYear(person: AozoraPerson): number | null {
  const year = Number(person.died.slice(0, 4));

  return Number.isInteger(year) && year > 0 ? year : null;
}

function toPerson(row: Record<string, string>): AozoraPerson {
  return {
    id: row['人物ID'],
    name: `${row['姓']}${row['名']}`,
    nameReading: `${row['姓読み']}${row['名読み']}`,
    role: row['役割フラグ'],
    born: row['生年月日'],
    died: row['没年月日'],
  };
}

function toWork(rows: Record<string, string>[]): AozoraWork {
  const [row] = rows;

  return {
    workId: row['作品ID'],
    title: row['作品名'],
    titleReading: row['作品名読み'],
    subtitle: row['副題'],
    originalTitle: row['原題'],
    firstPublished: row['初出'],
    ndc: row['分類番号'],
    orthography: row['文字遣い種別'],
    cardUrl: row['図書カードURL'],
    textUrl: row['テキストファイルURL'],
    textUpdated: row['テキストファイル最終更新日'],
    people: rows.map(toPerson),
    baseEdition: {
      title: row['底本名1'],
      publisher: row['底本出版社名1'],
      firstEdition: row['底本初版発行年1'],
      parentTitle: row['底本の親本名1'],
      parentPublisher: row['底本の親本出版社名1'],
      parentFirstEdition: row['底本の親本初版発行年1'],
    },
    inputBy: row['入力者'],
    proofreadBy: row['校正者'],
  };
}

/** Why a work cannot be used, or null when it can. */
function findRejection(work: AozoraWork, rows: Record<string, string>[]): string | null {
  if (rows[0]['作品著作権フラグ'] !== 'なし') {
    return 'work still in copyright';
  }

  if (rows.some(row => row['人物著作権フラグ'] !== 'なし')) {
    return 'a contributor still in copyright';
  }

  const years = work.people.map(deathYear);

  if (years.some(year => year === null)) {
    return 'a contributor with an unknown year of death';
  }

  if (years.some(year => year! > LATEST_YEAR_OF_DEATH)) {
    return `a contributor died after ${LATEST_YEAR_OF_DEATH}`;
  }

  if (work.orthography !== '新字新仮名') {
    return `orthography ${work.orthography}`;
  }

  const isPlainTextFile = /\.zip$/i.test(work.textUrl) && /^https:\/\/www\.aozora\.gr\.jp\//.test(work.textUrl);

  return isPlainTextFile ? null : 'no text file on aozora.gr.jp';
}

export async function downloadCatalogue(directory: string): Promise<void> {
  const path = join(directory, CATALOGUE_FILE);

  if (existsSync(path)) {
    return;
  }

  mkdirSync(directory, { recursive: true });
  console.log('Downloading the Aozora Bunko catalogue');
  const response = await fetch(AOZORA_CATALOGUE_URL, { headers: { 'User-Agent': 'AkaruiContentPipeline/1.0' } });

  if (!response.ok) {
    throw new Error(`Could not download ${AOZORA_CATALOGUE_URL}: ${response.status}`);
  }

  const archive = unzipSync(new Uint8Array(await response.arrayBuffer()));
  const csv = Object.entries(archive).find(([name]) => name.endsWith('.csv'));

  if (!csv) {
    throw new Error('The Aozora Bunko catalogue archive holds no CSV file.');
  }

  writeFileSync(path, csv[1]);
}

export function chooseWorks(directory: string): CatalogueChoice {
  const records = parseCsvRecords(readFileSync(join(directory, CATALOGUE_FILE), 'utf-8'));
  const rowsByWork = new Map<string, Record<string, string>[]>();

  for (const record of records) {
    const rows = rowsByWork.get(record['作品ID']) ?? [];
    rows.push(record);
    rowsByWork.set(record['作品ID'], rows);
  }

  const accepted: AozoraWork[] = [];
  const rejections: Record<string, number> = {};

  for (const rows of rowsByWork.values()) {
    const work = toWork(rows);
    const rejection = findRejection(work, rows);

    if (rejection) {
      rejections[rejection] = (rejections[rejection] ?? 0) + 1;
    } else {
      accepted.push(work);
    }
  }

  accepted.sort((first, second) => first.workId.localeCompare(second.workId));

  return { accepted, rejections };
}
