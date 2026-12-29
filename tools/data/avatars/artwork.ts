/** Original Akarui portraits. Everything is drawn in the same 100-unit, circular safe area. */
import type { AvatarId } from '../../../engine/core/identity.ts';

const ink = '#34394a';
const ivory = '#fffaf0';
const blush = '#f49a8f';
const red = '#db6354';
const orange = '#eb9859';
const leaf = '#549276';
const pool = '#d1eae9';
const sky = '#dce9fa';
const peach = '#f9e2cc';
const pink = '#fae0e3';
const lilac = '#e9e3f5';
const butter = '#f9edc8';

function shape(fill: string, path: string) {
  return `<path fill="${fill}" d="${path}"/>`;
}

function line(path: string, color = ink, width = 2.3) {
  return `<path d="${path}" fill="none" stroke="${color}" stroke-width="${width}" stroke-linecap="round" stroke-linejoin="round"/>`;
}

function oval(fill: string, centerX: number, centerY: number, radiusX: number, radiusY = radiusX) {
  return `<ellipse fill="${fill}" cx="${centerX}" cy="${centerY}" rx="${radiusX}" ry="${radiusY}"/>`;
}

function mirror(half: string) {
  return half + `<g transform="translate(100 0) scale(-1 1)">${half}</g>`;
}

function eyes(height: number, color = ink, separation = 12) {
  return mirror(oval(color, 50 - separation, height, 2.2, 2.8));
}

function smile(height: number, separation = 12) {
  return eyes(height, ink, separation) + mirror(oval(blush, 46 - separation, height + 5, 3.6, 2))
    + line(`M46 ${height + 4}q4 5 8 0`, ink, 2);
}

function muzzle() {
  return shape(ink, 'M46 57Q50 55 54 57Q55 59 50 62Q45 59 46 57')
    + line('M50 61q-3 5-7 2m7-2q3 5 7 2', ink, 1.8);
}

function portrait(background: string, ...layers: string[]) {
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100" width="240" height="240">${oval(background, 50, 50, 50)}${layers.join('')}</svg>`;
}

const roundHead = 'M17 57C17 38 30 26 50 26S83 38 83 57C83 82 17 82 17 57';
const pointyEars = 'M19 47Q16 19 22 19Q34 20 43 33';
const earInset = 'M23 38Q21 25 24 25L35 32Z';
const bowl = 'M15 45H85Q81 75 55 77H45Q19 75 15 45';
const feet = 'M37 69H63V78Q50 81 37 78Z';
const cake = 'M20 65Q19 52 37 25Q50 9 63 25Q81 52 80 65Q79 78 50 78Q21 78 20 65';
const foxCheeks = 'M14 48Q36 41 50 63Q64 41 86 48Q77 74 50 79Q23 74 14 48';
const rice = shape(ivory, cake);

export const portraits: Record<AvatarId, string> = {
  tanuki: portrait(pool,
    mirror(oval('#925f49', 28, 32, 11) + oval('#664438', 28, 32, 6)),
    shape('#c8885a', roundHead), oval('#ffedcc', 50, 64, 23, 12),
    mirror(shape('#5f4442', 'M23 54Q28 38 42 43L50 49V55Q44 65 32 62Q22 61 23 54')),
    eyes(52, ivory, 14), muzzle(),
    shape(leaf, 'M48 30Q39 13 67 14Q67 32 48 30'), line('M44 32L59 20', '#3b7054', 2)),
  neko: portrait(sky, mirror(shape(ivory, pointyEars) + shape(blush, earInset)),
    shape(ivory, roundHead), shape(orange, 'M24 36Q39 19 61 28Q58 42 44 41Q32 41 24 36'),
    eyes(52, ink, 13), muzzle(),
    mirror(line('M25 55l-9-2m10 7-9 2', ink, 1.8) + oval(blush, 32, 58, 4, 2))),
  kitsune: portrait(butter,
    mirror(shape('#d96836', 'M19 49Q13 12 22 16Q35 20 44 33') + shape(ink, 'M16.8 29Q16 11 24 17L30 20Z')),
    shape('#e67b3e', 'M14 48Q50 3 86 48L50 75Z'), shape(ivory, foxCheeks),
    mirror(line('M31 44q4 6 9 3') + line('M33 39l4 1', ivory, 2.6)),
    oval(ink, 50, 60, 4, 3), line('M50 62v4')),
  shiba: portrait(pink, mirror(shape('#a9663c', pointyEars) + shape('#eead76', earInset)),
    shape(orange, roundHead), shape(ivory, 'M17 56Q33 60 41 55Q50 49 59 55Q67 60 83 56C83 84 17 84 17 56'),
    mirror(oval(ivory, 36, 42, 4, 2.6)), eyes(50, ink, 14), muzzle()),
  usagi: portrait(lilac,
    mirror('<g transform="rotate(-12 37 33)">' + oval(ivory, 37, 33, 9, 22) + oval('#f2b6ae', 37, 31, 4, 14) + '</g>'),
    oval(ivory, 50, 60, 29, 22), eyes(58),
    mirror(oval(blush, 33, 64, 4, 2.5)), line('M47 62l6 5m0-5-6 5', ink, 1.8)),
  suzume: portrait(pool,
    shape('#91543f', 'M36 61L14 49Q17 65 29 68'), oval('#bb7147', 52, 50, 28, 29),
    shape(ivory, 'M27 46Q41 32 56 43L79 40Q88 75 56 79Q29 82 27 46'),
    shape('#955337', 'M23 47Q48 45 51 61Q43 74 20 66Q27 59 23 47'),
    oval(ink, 61, 46, 3), oval('#715048', 54, 54, 4), shape('#e69e44', 'M76 45L90 51L76 56Z'),
    line('M28 53l9 2m-8 4 5 1', '#dca779', 2)),
  fukuro: portrait(peach,
    shape('#7c5a4e', 'M22 19Q37 27 50 26Q63 27 78 19L77 38Q91 82 50 82Q9 82 23 38Z'),
    oval('#e2ad78', 50, 62, 21, 19),
    mirror(oval(ivory, 37, 46, 16) + oval(ink, 37, 46, 7) + oval(ivory, 39, 44, 2)),
    shape('#ed9f37', 'M44 53L50 50L56 53L50 61Z'),
    line('M38 65l4 3 4-3m8 0 4 3 4-3M46 72l4 3 4-3', ivory)),
  panda: portrait('#dfeada', mirror(oval(ink, 27, 31, 11)), shape(ivory, roundHead),
    mirror('<g transform="rotate(24 36 52)">' + oval(ink, 36, 52, 8, 10) + oval(ivory, 37, 50, 2.5) + '</g>'),
    muzzle()),
  koi: portrait(sky,
    line('M17 71q10 4 21 1m27-44q11-3 15 4', '#87b9d0', 2),
    shape(red, 'M39 53Q21 34 12 40L17 53L12 67Q27 73 39 53'), oval(ivory, 57, 53, 29, 19),
    shape(red, 'M42 37Q66 29 78 40Q77 50 66 50Q53 47 48 58Q41 54 42 37'),
    oval(red, 39, 59, 6), oval(ink, 72, 54, 3), line('M84 57l-4 1', ink, 1.6),
    shape('#f6b4a1', 'M52 55Q59 61 54 65L42 65Z'), oval(ivory, 85, 35, 4), oval(ivory, 81, 25, 2)),
  kame: portrait(pool,
    mirror(shape('#6bb69a', 'M20 39Q4 46 17 63Q29 56 32 42') + oval('#6bb69a', 32, 74, 7)),
    oval('#427c63', 50, 57, 27, 25), oval('#91bf72', 50, 57, 22, 21),
    line('M34 42l8 9h16l8-9M42 51l-6 11 7 9h14l7-9-6-11M36 62h-9m37 0h9M43 71l-2 6m16-6 2 6', '#427c63', 2.8),
    oval('#91d2a9', 50, 30, 17, 15), smile(28, 8)),
  onigiri: portrait('#cce5e0', rice, shape('#354d50', 'M38 61H62V78Q50 80 38 78Z'), smile(47),
    line('M43 31l3-3m6 6 3 1', '#e1ceb1', 2)),
  matcha: portrait(butter, shape('#518272', feet), shape('#73ae93', bowl),
    oval(ivory, 50, 45, 35, 10), oval('#92b34c', 50, 46, 30, 7),
    line('M31 46q6-4 12-2m-4-15c-8-7 5-8 0-15m13 14c-6-6 5-8 0-14', ivory, 3),
    smile(62, 10)),
  sakura: portrait('#d8e9f5',
    ...[0, 72, 144, 216, 288].map(angle => `<g transform="rotate(${angle} 50 50)">`
      + shape('#ee8b9c', 'M50 54Q19 30 43 13L50 20L57 13Q81 30 50 54') + line('M50 50V32', '#fab9be', 3) + '</g>'),
    oval('#ffe4af', 50, 50, 14), smile(48, 7)),
  wasabi: portrait('#e4ebcc',
    shape(leaf, 'M46 40Q16 34 23 18Q36 15 44 27Q39 12 53 10Q64 16 55 31Q69 12 79 24Q79 40 46 40'),
    shape('#a0bf59', 'M32 43Q34 28 64 35Q80 45 57 79Q48 90 39 73Q31 56 32 43'),
    line('M37 65l10 3m10-3 7-2M45 74l9 1', '#6c953d', 3), smile(49, 9)),
  ninja: portrait(lilac, shape(red, 'M26 47Q14 29 10 38L17 46L9 52Q16 60 26 47'),
    oval(ink, 50, 51, 32, 32), shape('#535973', 'M24 41Q37 15 65 27L76 36Q47 30 24 41'),
    shape(red, 'M19 41Q50 29 81 41L82 49Q50 39 18 49Z'),
    shape('#ffe0b5', 'M25 51Q50 42 75 51Q72 62 50 62Q28 62 25 51'),
    eyes(54), line('M36 71q11 6 22 2', '#555c75', 3)),
  fuji: portrait(sky, oval('#ef8372', 69, 30, 14),
    shape('#6a92b9', 'M10 74Q30 52 40 29H59Q71 56 90 74Z'),
    shape(ivory, 'M31 47L40 29H59L69 48L58 44L51 51L43 43Z'),
    smile(60, 11), line('M15 37h15M68 77h14', ivory, 4)),
  daruma: portrait(peach, shape(red, 'M18 61C18 2 82 2 82 61Q82 82 50 82Q18 82 18 61'),
    oval(ivory, 50, 45, 25, 19), eyes(45, ink, 11),
    mirror(line('M30 36q4-5 13 0m-10 20 6-3-1 5', ink, 2.5) + line('M34 67l-2 5', '#ffca6f', 3)),
    line('M46 54q4-2 8 0', ink), line('M43 70l-1 5m8-4v5m7-6 1 5', '#ffca6f', 3)),
  ramen: portrait('#d5e7ee', shape(red, feet), shape(red, bowl),
    oval(ivory, 50, 45, 35, 9), oval('#db974e', 50, 45, 30, 6),
    line('M45 41L76 14M53 44L84 22', '#835e44', 3),
    oval(ivory, 33, 38, 10, 11), oval('#f5b942', 33, 39, 6),
    line('M46 42q5 5 10 0t10 0m-20 5q5 5 10 0t10 0', '#ffe099', 2),
    line('M24 56Q50 64 76 56', ivory, 3), eyes(66, ivory, 9), line('M47 69q3 3 6 0', ivory, 1.6)),
  dango: portrait(lilac,
    '<g transform="rotate(28 50 50)">' + line('M50 14V89', '#ab7455', 4) + oval('#83b988', 50, 68, 14, 13)
      + oval(ivory, 50, 47, 14, 13) + oval('#ed9ca2', 50, 26, 14, 13) + smile(45, 7) + '</g>'),
  daikon: portrait('#d4e9e2', shape(leaf, 'M46 38Q21 27 31 17Q42 16 45 29Q40 11 52 12Q64 12 55 29Q69 12 75 22Q80 35 46 38'),
    shape(ivory, 'M33 43Q33 32 56 34Q73 36 67 53Q62 73 35 84Q42 70 33 43'),
    line('M58 60l5 1M54 68l4 1', '#e1c7ac', 2.5), smile(49, 9)),
};
