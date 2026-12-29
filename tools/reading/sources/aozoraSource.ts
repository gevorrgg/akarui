/** Aozora Bunko works, as SourceText records with their full provenance. */
import { existsSync } from 'node:fs';
import { join } from 'node:path';
import { SOURCES_DIRECTORY } from '../paths.ts';
import { translatedPassages } from './translationSource.ts';
import { aozoraArchivePath, AOZORA_DIRECTORY } from '../acquire.ts';
import type { Contributor, SourceText } from '../pipeline/types.ts';
import { chooseWorks, LICENCE_POLICY, type AozoraPerson, type AozoraWork } from './aozoraCatalogue.ts';
import { parseAozoraText, readAozoraArchive } from './aozoraText.ts';

export const AOZORA_SOURCE = {
  id: 'aozora',
  name: 'Aozora Bunko (青空文庫)',
  url: 'https://www.aozora.gr.jp/',
  licence: 'Public domain (works whose authors and translators died in or before 1945)',
  licenceUrl: 'https://www.aozora.gr.jp/guide/kijyunn.html',
  attribution: 'Texts prepared by the volunteers of Aozora Bunko (https://www.aozora.gr.jp/). Each text keeps its base edition, input and proofreading credits.',
  notes: `${LICENCE_POLICY} Processing: Aozora Bunko notes ［＃…］ removed; ruby 《》 kept as the source's readings; characters given by JIS X 0213 or Unicode code restored; paragraph indents removed; nothing else changed.`,
};

export interface Rejected {
  uid: string;
  title: string;
  reason: string;
}

const ROLES: Record<string, Contributor['role']> = { 著者: 'author', 翻訳者: 'translator', 編者: 'editor', 校訂者: 'editor' };

function toContributor(person: AozoraPerson): Contributor {
  return { name: person.name, nameReading: person.nameReading, role: ROLES[person.role] ?? 'other', born: person.born, died: person.died };
}

function toSourceText(work: AozoraWork, importDate: string): { text?: SourceText; rejection?: string } {
  const path = aozoraArchivePath(work.textUrl);

  if (!existsSync(path)) {
    return { rejection: 'not downloaded (run npm run reading:acquire)' };
  }

  let parsed;

  try {
    parsed = parseAozoraText(readAozoraArchive(path));
  } catch (error) {
    return { rejection: `unreadable file: ${error instanceof Error ? error.message : String(error)}` };
  }

  if (parsed.problems.length > 0) {
    return { rejection: parsed.problems.join(', ') };
  }

  const translation = translatedPassages(join(SOURCES_DIRECTORY, 'aozora-translations'), work.workId, parsed.paragraphs);
  const translationCredit = translation.translation ? ' English translation written for Akarui, distributed with the app.' : '';
  const contributors = work.people.map(toContributor);
  const people = contributors.map(person => `${person.name} (${person.role}, d. ${person.died?.slice(0, 4)})`).join('; ');

  return {
    text: {
      uid: `aozora:${work.workId}`,
      sourceId: AOZORA_SOURCE.id,
      sourceReference: work.workId,
      sourceUrl: work.cardUrl,
      title: work.title,
      titleReading: work.titleReading,
      subtitle: work.subtitle || undefined,
      contributors,
      origin: 'public-domain',
      licence: `Public domain: ${people}.` + translationCredit,
      licenceUrl: AOZORA_SOURCE.licenceUrl,
      attribution: `${work.title} by ${contributors.filter(person => person.role === 'author').map(person => person.name).join('、')}. Text from Aozora Bunko (${work.cardUrl}); input: ${work.inputBy}; proofreading: ${work.proofreadBy}.`,
      publication: {
        baseEdition: [work.baseEdition.title, work.baseEdition.publisher, work.baseEdition.firstEdition].filter(Boolean).join('、'),
        parentEdition: [work.baseEdition.parentTitle, work.baseEdition.parentPublisher, work.baseEdition.parentFirstEdition].filter(Boolean).join('、'),
        firstPublished: work.firstPublished,
        originalTitle: work.originalTitle,
        colophon: parsed.colophon,
        textFile: work.textUrl,
      },
      processingNotes: [`Imported ${importDate} from ${work.textUrl} (revision ${work.textUpdated}); cleaned as the source's notes describe.`],
      ...translation,
      paragraphs: parsed.paragraphs,
      headingIndexes: parsed.headingIndexes,
      sourceRuby: parsed.ruby,
      sourceClassification: work.ndc || undefined,
      statedCategories: [],
      tags: [],
      sourceRevision: work.textUpdated,
    },
  };
}

export function loadAozoraTexts(importDate: string): { texts: SourceText[]; rejected: Rejected[]; catalogueRejections: Record<string, number> } {
  if (!existsSync(AOZORA_DIRECTORY)) {
    return { texts: [], rejected: [], catalogueRejections: {} };
  }

  const { accepted, rejections } = chooseWorks(AOZORA_DIRECTORY);
  const texts: SourceText[] = [];
  const rejected: Rejected[] = [];

  for (const work of accepted) {
    const { text, rejection } = toSourceText(work, importDate);

    if (text) {
      texts.push(text);
    } else {
      rejected.push({ uid: `aozora:${work.workId}`, title: work.title, reason: rejection! });
    }
  }

  return { texts, rejected, catalogueRejections: rejections };
}
