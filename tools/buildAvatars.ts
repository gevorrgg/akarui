/** Rasterize the original vector set once, not with a different SVG renderer in each mobile app. */
import { writeFileSync } from 'node:fs';
import { Resvg } from '@resvg/resvg-js';
import { AVATAR_IDS } from '../engine/core/identity.ts';
import { portraits } from './data/avatars/artwork.ts';

const avatars = AVATAR_IDS.map(id => [id, new Resvg(portraits[id]).render().asPng().toString('base64')]);
writeFileSync('public/content/avatars.json', JSON.stringify(Object.fromEntries(avatars)) + '\n');
