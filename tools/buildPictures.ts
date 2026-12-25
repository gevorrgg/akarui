/** Writes public/content/pictures.json from the pictures in tools/data/pictures.ts: `npm run pictures`. */
import { writeFileSync } from 'node:fs';
import type { PicturesFile } from '../engine/content/types.ts';
import { KANJI_PICTURES } from './data/pictures.ts';

const picturesFile: PicturesFile = { pictures: KANJI_PICTURES };

writeFileSync('public/content/pictures.json', JSON.stringify(picturesFile));
console.log(`Wrote ${Object.keys(KANJI_PICTURES).length} pictures.`);
