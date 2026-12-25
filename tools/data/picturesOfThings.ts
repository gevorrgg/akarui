/** Pictures of kanji that look like an animal, a part of the body or a thing. pictures.ts says how they are drawn. */
import type { KanjiPicture } from '../../engine/content/types.ts';
import { area, areaBetween, circle, ellipse, line, rectangle } from './pictureShapes.ts';

const ANIMALS: Record<string, KanjiPicture> = {
  竜: {
    hint: 'A winged dragon: horns on its head, wings spread wide, and a curling tail.',
    shapes: [
      area('M38 50C28 30 16 20 2 16C2 36 5 52 12 68C17 59 23 59 27 66C30 59 34 57 40 60Z'), area('M71 50C81 30 93 20 107 16C107 36 104 52 97 68C92 59 86 59 82 66C79 59 75 57 69 60Z'),
      area('M30 50C22 70 26 92 48 97C62 107 90 108 100 97C104 92 104 86 101 80L107 78L95 64L85 80L91 81C91 91 74 92 68 88C82 84 86 66 78 50Z'),
      areaBetween([34, 24], [27, 3], [48, 15]), areaBetween([62, 14], [80, 2], [77, 22]),
      area('M30 30C30 14 78 12 80 28C82 40 72 52 54 52C38 52 30 42 30 30Z'), circle(43, 35, 2.5), circle(67, 33, 2.5),
    ],
  },
  馬: {
    hint: 'A horse: the mane blows behind its head, and four legs gallop below.',
    shapes: [
      areaBetween([32, 14], [36, 1], [46, 12]),
      area('M24 14C40 8 66 6 84 12C96 18 98 28 90 32L62 34L62 54C86 50 103 62 102 78C101 92 96 104 86 107L74 100L78 86L24 88L22 105L6 105L10 78C14 68 22 60 24 46Z'), circle(74, 19, 2.5),
    ],
  },
  羊: {
    hint: 'The head of a sheep, with two curled horns on top.',
    shapes: [
      area('M46 30C36 2 6 4 5 25C5 38 19 41 25 32C18 30 18 20 26 20C32 20 36 28 38 36Z'), area('M64 30C74 2 104 4 105 25C105 38 91 41 85 32C92 30 92 20 84 20C78 20 74 28 72 36Z'),
      ellipse(16, 58, 13, 6), ellipse(94, 56, 13, 6),
      area('M32 30C44 22 66 22 78 30C82 60 70 105 55 106C40 105 28 60 32 30Z'), circle(43, 58, 2.5), circle(67, 57, 2.5),
    ],
  },
  虫: {
    hint: 'A beetle with feelers, six legs and a round body.',
    shapes: [
      line('M48 10L38 2M62 10L72 2M22 46L5 36M21 60L3 62M88 44L104 34M89 58L107 60M24 94L8 105M88 92L104 104'),
      ellipse(55, 90, 37, 16), ellipse(55, 50, 35, 26), circle(55, 17, 11),
    ],
  },
  貝: {
    hint: 'A shell with its ribs. Shells were the first money.',
    shapes: [area('M32 80L20 104L90 104L78 80C100 68 104 32 78 12C64 0 46 0 32 12C6 32 10 68 32 80Z'), line('M44 80L28 20M55 80L55 4M66 80L82 20')],
  },
  亀: {
    hint: 'A turtle from above: its head, its shell and its tail.',
    shapes: [
      ellipse(14, 46, 11, 7), ellipse(94, 44, 11, 7), ellipse(16, 88, 11, 7),
      area('M56 86C56 106 98 108 103 92L104 80L92 80C92 90 78 92 72 86Z'), circle(54, 20, 16), ellipse(54, 62, 39, 33), circle(47, 16, 2), circle(61, 15, 2),
    ],
  },
  象: {
    hint: 'An elephant with big ears and a long trunk.',
    shapes: [
      area('M36 22C10 6 1 36 7 62C14 76 30 66 38 52Z'), area('M74 20C100 4 109 34 102 60C95 74 80 64 72 50Z'),
      area('M32 28C34 6 76 4 78 26C80 46 74 56 67 64C70 84 66 103 52 106C40 107 36 97 42 92C52 92 51 78 47 66C38 58 30 46 32 28Z'), circle(42, 36, 2.5), circle(67, 34, 2.5),
    ],
  },
  鹿: {
    hint: 'The head of a deer under its antlers.',
    shapes: [
      line('M44 30C38 20 26 22 18 6M31 19L36 4M66 28C72 18 86 20 94 5M81 17L76 3'), area('M36 38C24 28 10 32 5 42C16 52 28 50 37 48Z'), area('M74 36C86 26 100 30 105 40C94 50 82 48 73 46Z'),
      area('M34 34C46 24 66 24 76 34C82 56 70 72 68 90C62 107 48 107 42 92C40 74 28 56 34 34Z'), circle(44, 54, 2.5), circle(66, 53, 2.5), ellipse(55, 95, 6, 4),
    ],
  },
  巣: {
    hint: 'Three hungry chicks look out of a nest in a tree.',
    shapes: [
      circle(32, 20, 10), circle(55, 17, 10), circle(80, 17, 10), areaBetween([50, 74], [62, 74], [100, 90], [92, 101], [63, 86], [63, 106], [49, 106], [49, 86], [16, 102], [9, 91]),
      area('M18 30L95 26C96 54 84 74 56 74C30 74 18 56 18 30Z'),
    ],
  },
  鬼: {
    hint: 'A demon with a horn on its head and wild legs.',
    shapes: [areaBetween([42, 20], [54, 1], [66, 19]), area('M20 22C36 12 76 10 90 20C96 40 90 58 78 62L106 88L102 106L62 104L52 66L20 106L4 98L34 62C22 58 14 40 20 22Z'), circle(38, 36, 3), circle(70, 34, 3)],
  },
};

const PARTS_OF_THE_BODY: Record<string, KanjiPicture> = {
  耳: { hint: 'An ear with its folds.', shapes: [area('M28 22C40 2 86 0 92 30C96 54 82 64 80 86C78 106 58 109 52 94C48 82 34 82 26 64C20 48 20 34 28 22Z'), line('M44 40C48 20 76 20 76 40C76 54 62 56 62 72')] },
  首: { hint: 'A head: the hair stands up above the face.', shapes: [line('M34 42C32 28 26 20 20 10M46 38C44 24 42 14 38 5M66 38C68 24 72 14 78 5M78 42C82 28 88 20 96 12'), area('M24 58C24 28 86 26 87 56C88 84 78 105 55 106C32 105 24 86 24 58Z')] },
  爪: {
    hint: 'Three long claws reach down.',
    shapes: [
      area('M27 32L45 32C44 62 32 94 5 105C18 82 26 58 27 32Z'), area('M46 28L64 28C65 60 62 90 55 107C49 90 46 60 46 28Z'), area('M64 26L82 24C88 56 98 82 107 104C84 86 70 56 64 26Z'),
      area('M24 38C22 18 60 2 80 6C92 10 90 32 80 36C62 44 38 48 24 38Z'),
    ],
  },
  面: { hint: 'A mask: an eye on each side and a long nose between them.', shapes: [area('M12 26C36 12 76 10 99 22C107 44 103 76 92 98C70 107 38 108 20 100C6 76 4 48 12 26Z'), ellipse(28, 60, 7, 5), ellipse(82, 57, 7, 5)] },
  血: {
    hint: 'A drop of blood falls into a dish.',
    shapes: [area('M56 4C70 22 74 34 64 41C54 47 42 41 42 30C42 22 50 14 56 4Z'), area('M14 48L94 43C96 64 88 80 78 86L32 86C20 80 14 64 14 48Z'), rectangle(4, 82, 105, 93)],
  },
};

const TOOLS_AND_CLOTHES: Record<string, KanjiPicture> = {
  弓: { hint: 'A bow, bent and ready, with its string.', shapes: [line('M24 10L48 102'), area('M20 6C62 2 92 16 80 34C74 44 92 46 92 58C94 86 76 106 50 107L46 98C70 94 80 78 79 62C78 54 58 48 66 32C70 20 48 14 22 16Z')] },
  矢: { hint: 'An arrow: the point above, the feathers below.', shapes: [areaBetween([49, 28], [60, 28], [60, 90], [49, 90]), areaBetween([54, 2], [82, 34], [27, 38]), areaBetween([49, 54], [49, 78], [14, 107], [8, 92]), areaBetween([60, 54], [60, 78], [92, 106], [100, 91])] },
  舟: { hint: 'A small boat from above, with an oar across it.', shapes: [area('M56 3C80 12 88 32 88 60C88 84 84 98 76 106L32 106C24 98 22 84 22 60C22 32 32 12 56 3Z'), areaBetween([3, 56], [20, 58], [106, 50], [106, 58], [20, 66], [3, 68])] },
  皿: { hint: 'A deep dish on a flat foot.', shapes: [area('M12 30L98 25C100 52 92 72 80 80L30 81C18 74 12 52 12 30Z'), rectangle(5, 77, 104, 90)] },
  傘: {
    hint: 'An open umbrella with four people under it.',
    shapes: [rectangle(51, 50, 60, 106), area('M55 3C84 16 100 32 107 52C98 46 90 47 84 56C76 47 64 47 55 56C46 47 34 47 26 56C20 47 10 48 3 54C10 34 26 16 55 3Z')],
  },
  衣: { hint: 'A robe with wide sleeves.', shapes: [area('M42 12L68 12L105 42L95 60L78 48L84 104L26 104L32 50L14 64L3 47Z'), line('M42 12L56 46L68 12')] },
  糸: {
    hint: 'A twisted skein of thread, with loose ends below.',
    shapes: [line('M36 78C34 90 24 96 10 103M54 82L54 107M72 78C78 88 86 96 100 102'), ellipse(55, 58, 33, 23), ellipse(56, 26, 28, 23), line('M38 12C48 24 64 34 80 40M28 48C46 52 66 64 78 74')],
  },
  王: { hint: 'A king with a crown and a wide robe.', shapes: [area('M30 34L80 34L84 58L105 100L5 101L26 58Z'), areaBetween([24, 34], [16, 6], [38, 17], [54, 3], [72, 17], [94, 5], [86, 34])] },
  串: { hint: 'Two pieces of food on a skewer.', shapes: [rectangle(51, 3, 58, 107), area('M18 14L92 12C96 30 94 42 86 46L26 48C16 42 14 28 18 14Z'), area('M14 54L96 52C100 68 98 82 90 86L22 88C12 82 10 68 14 54Z')] },
};

const PLACES_AND_PLANTS: Record<string, KanjiPicture> = {
  竹: {
    hint: 'Two stems of bamboo with their narrow leaves.',
    shapes: [
      rectangle(31, 44, 43, 105), rectangle(74, 36, 86, 105), line('M31 74L43 74M74 70L86 70'), area('M34 10C40 28 28 48 8 57C6 38 16 20 34 10Z'), area('M22 46C32 32 48 30 58 39C50 51 34 53 22 46Z'),
      area('M73 5C79 24 66 44 47 54C45 36 55 17 73 5Z'), area('M62 38C74 22 94 20 106 29C96 42 78 46 62 38Z'),
    ],
  },
  米: {
    hint: 'Grains of rice on all sides of the stalk.',
    shapes: [
      ellipse(54, 23, 8, 19), ellipse(54, 84, 8, 22), ellipse(26, 49, 18, 6), ellipse(82, 46, 18, 6), area('M20 18C36 18 45 28 45 43C29 43 20 33 20 18Z'), area('M86 13C86 30 77 41 63 41C63 25 72 14 86 13Z'),
      area('M6 94C8 72 24 56 48 55C46 78 30 92 6 94Z'), area('M102 94C80 92 64 78 61 55C84 57 100 72 102 94Z'),
    ],
  },
  豆: { hint: 'A bowl of beans on a high stand, with its lid.', shapes: [areaBetween([42, 62], [70, 62], [78, 90], [34, 90]), area('M20 34L88 31C90 54 82 66 70 67L42 68C28 66 20 54 20 34Z'), rectangle(8, 84, 102, 97), area('M20 28C26 8 84 6 90 26Z')] },
  戸: { hint: 'A door with one leaf and a handle.', shapes: [rectangle(18, 10, 92, 105), line('M28 26L82 26L82 60L28 60Z'), circle(82, 76, 4)] },
  井: { hint: 'The wooden frame of a well from above, with water in the middle.', shapes: [areaBetween([14, 32], [94, 24], [95, 38], [15, 46]), areaBetween([5, 58], [103, 52], [104, 66], [6, 72]), rectangle(34, 6, 47, 104), rectangle(61, 3, 74, 106), ellipse(54, 49, 14, 13), line('M46 49C50 45 54 53 62 48')] },
  羽: {
    hint: 'Two wings with their long feathers.',
    shapes: [
      area('M50 8C54 40 54 74 50 106C42 104 38 98 38 90C28 94 18 88 18 78C8 78 2 70 5 60C2 38 18 12 50 8Z'), area('M94 4C99 40 99 74 95 106C87 104 83 98 83 90C73 94 62 88 63 77C56 76 52 68 54 58C52 36 64 8 94 4Z'),
      line('M38 90C40 72 42 56 42 40M18 78C22 62 28 50 34 40M83 90C85 72 87 54 87 38M63 77C68 60 74 48 80 38'),
    ],
  },
  卵: { hint: 'Two eggs with a yolk in each.', shapes: [area('M34 8C52 12 62 40 60 64C58 88 46 100 32 100C16 100 5 86 5 64C5 40 18 8 34 8Z'), area('M82 10C98 14 107 42 106 64C104 88 94 102 80 102C66 102 56 88 57 64C58 40 68 10 82 10Z'), circle(32, 58, 10), circle(82, 56, 10)] },
  州: {
    hint: 'A river with sandbanks between its streams.',
    shapes: [area('M22 6C34 34 28 72 4 104L105 104C98 72 100 34 96 6Z'), ellipse(25, 52, 7, 16), ellipse(48, 52, 7, 16), ellipse(76, 52, 7, 16)],
  },
  北: {
    hint: 'Two people sit back to back, sheltering from the cold north wind.',
    shapes: [
      circle(36, 12, 10), circle(65, 10, 10), areaBetween([30, 24], [46, 24], [46, 80], [52, 82], [14, 104], [5, 92], [30, 76], [30, 60], [9, 61], [8, 48], [30, 46]),
      areaBetween([57, 22], [72, 22], [72, 46], [94, 30], [102, 42], [72, 64], [72, 86], [92, 86], [92, 76], [105, 76], [104, 101], [64, 101], [57, 92]),
    ],
  },
  夕: { hint: 'The moon shows only a part of itself: it is early evening.', shapes: [area('M52 3C78 10 100 34 96 58C90 88 52 107 14 105C44 92 62 74 60 54C58 40 40 44 18 60C12 42 30 14 52 3Z')] },
};

export const PICTURES_OF_THINGS: Record<string, KanjiPicture> = { ...ANIMALS, ...PARTS_OF_THE_BODY, ...TOOLS_AND_CLOTHES, ...PLACES_AND_PLANTS };
