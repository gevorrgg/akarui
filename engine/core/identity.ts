/** The learner's public-facing name is independent of the chosen training profile. */
import { RandomSource } from './random.ts';

/** Permanent content keys, not positions in a gallery. */
export const AVATAR_IDS = [
  'tanuki', 'neko', 'kitsune', 'shiba', 'usagi', 'suzume', 'fukuro', 'panda', 'koi', 'kame',
  'onigiri', 'matcha', 'sakura', 'wasabi', 'ninja', 'fuji', 'daruma', 'ramen', 'dango', 'daikon',
] as const;

export type AvatarId = typeof AVATAR_IDS[number];

export interface LearnerIdentity {
  name: string;
  avatarId: AvatarId;
  /** The oldest automatic name follows the learner to a new device. An edit always beats a default. */
  createdAt: number;
  editedAt?: number;
  /** Absent with a photo edit clock means that a previous photo was deliberately removed. */
  photo?: string;
  photoEditedAt?: number;
}

const modifiers = [
  'Sleepy', 'Curious', 'Shy', 'Lazy', 'Happy', 'Tiny', 'Silent', 'Lost', 'Dancing', 'Brave',
  'Gentle', 'Quiet', 'Sunny', 'Clever', 'Kind', 'Calm', 'Little', 'Lucky', 'Cozy', 'Dreamy',
  'Smiling', 'Golden', 'Swift', 'Silver', 'Playful', 'Cheerful', 'Patient', 'Merry', 'Bright', 'Wandering',
  'Friendly', 'Thoughtful', 'Laughing', 'Singing', 'Dashing', 'Nimble', 'Daring', 'Witty', 'Wise', 'Mellow',
  'Breezy', 'Peaceful', 'Lively', 'Grateful', 'Drowsy', 'Jolly', 'Dreaming', 'Bouncy', 'Snug', 'Dapper',
  'Sleepwalking', 'Fearless', 'Glowing', 'Giggling', 'Cuddly', 'Adventurous', 'Humming', 'Majestic', 'Starry', 'Misty',
  'Moonlit', 'Radiant', 'Rosy', 'Velvet', 'Wild', 'Snowy', 'Sparkling', 'Hiding', 'Skipping', 'Strolling',
  'Roaming', 'Blushing', 'Twinkling', 'Floating', 'Waving', 'Whistling', 'Doodling', 'Reading', 'Writing', 'Painting',
  'Stargazing', 'Sailing', 'Flying', 'Napping', 'Sneaky', 'Bashful', 'Joyful', 'Hopeful', 'Proud', 'Charming',
  'Graceful', 'Serene', 'Noble', 'Cool', 'Chatty', 'Bold', 'Soft', 'Waking', 'Polite', 'Caring',
];

const companions = [
  'Tanuki', 'Neko', 'Kitsune', 'Shiba', 'Usagi', 'Suzume', 'Fukuro', 'Panda', 'Koi', 'Kame',
  'Onigiri', 'Matcha', 'Sakura', 'Wasabi', 'Ninja', 'Fuji', 'Daruma', 'Ramen', 'Dango', 'Daikon',
  'Samurai', 'Shogun', 'Ronin', 'Sensei', 'Senpai', 'Kappa', 'Kodama', 'Tengu', 'Maneki Neko', 'Akita',
  'Calico', 'Bobtail', 'Tabby', 'Snow Monkey', 'Crane', 'Heron', 'Kingfisher', 'Nightingale', 'Swallow', 'Owl',
  'Pika', 'Serow', 'Red Panda', 'Otter', 'Sika Deer', 'Sparrow', 'Marten', 'Squirrel', 'Rabbit', 'Hare',
  'Sea Turtle', 'Carp', 'Goldfish', 'Pufferfish', 'Octopus', 'Orca', 'Dolphin', 'Seal', 'Dragon', 'Firefly',
  'Mochi', 'Daifuku', 'Taiyaki', 'Dorayaki', 'Melonpan', 'Wagashi', 'Castella', 'Anpan', 'Yokan', 'Konpeito',
  'Udon', 'Soba', 'Gyoza', 'Tempura', 'Sushi', 'Bento', 'Tamago', 'Edamame', 'Miso', 'Tofu',
  'Yuzu', 'Mikan', 'Momo', 'Ume', 'Kuri', 'Kabocha', 'Shiitake', 'Bamboo', 'Maple', 'Lotus',
  'Camellia', 'Iris', 'Chrysanthemum', 'Hydrangea', 'Sunflower', 'Plum Blossom', 'Origami Crane', 'Kokeshi', 'Komainu', 'Shiba Inu',
];

const illustrations = new Map<string, AvatarId>(AVATAR_IDS.map(id => [id, id]));
for (const [avatarId, aliases] of Object.entries({
  neko: ['maneki neko', 'calico', 'bobtail', 'tabby'], shiba: ['akita', 'shiba inu'], kame: ['sea turtle'],
  usagi: ['hare', 'rabbit'], suzume: ['sparrow', 'swallow'], koi: ['goldfish', 'carp'], fukuro: ['owl'],
  sakura: ['plum blossom', 'camellia'], ramen: ['udon', 'soba'], dango: ['mochi', 'daifuku'],
  matcha: ['matcha master'], ninja: ['ramen ninja'],
})) {
  for (const alias of aliases) illustrations.set(alias, avatarId as AvatarId);
}

/** Use a separate stream from study. Identical request clocks reproduce the same cross-platform vectors. */
export function suggestIdentity(now: number, previousName = ''): LearnerIdentity {
  const random = new RandomSource(now);
  const modifiersCount = modifiers.length;
  const special = ['Mochi Samurai', 'Ramen Ninja', 'Matcha Master'];
  const ordinaryCount = modifiersCount * companions.length;
  const total = ordinaryCount + special.length;
  const start = random.integerBelow(total);
  for (let offset = 0; ; offset++) {
    const index = (start + offset) % total;
    const companion = companions[Math.floor(index / modifiersCount)];
    const name = index < ordinaryCount ? modifiers[index % modifiersCount] + ' ' + companion : special[index - ordinaryCount];
    if (name === previousName) continue;
    const avatarId = illustrations.get((companion ?? name).toLowerCase()) ?? random.pick(AVATAR_IDS);
    return { name, avatarId, createdAt: now };
  }
}

export function isDisplayName(name: unknown): name is string {
  return typeof name === 'string' && name.trim() === name && name.length > 0 && [...name].length <= 80
    && !/[\u0000-\u001f\u007f-\u009f\u2028\u2029]/u.test(name) && /[^\s\u200b-\u200f\ufeff]/u.test(name);
}

export function isAvatarId(value: unknown): value is AvatarId {
  return typeof value === 'string' && AVATAR_IDS.some(id => id === value);
}

/** An intentional edit beats a new device's default; ties must resolve independently of import order. */
function preferredName(first: LearnerIdentity, second: LearnerIdentity): LearnerIdentity {
  if (first.editedAt !== second.editedAt) return (first.editedAt ?? -1) > (second.editedAt ?? -1) ? first : second;
  if (first.createdAt !== second.createdAt) return first.createdAt < second.createdAt ? first : second;
  if (first.name !== second.name) return first.name < second.name ? first : second;
  return first.avatarId < second.avatarId ? first : second;
}

function preferredPhoto(first: LearnerIdentity, second: LearnerIdentity): LearnerIdentity {
  if (first.photoEditedAt !== second.photoEditedAt) {
    return (first.photoEditedAt ?? -1) > (second.photoEditedAt ?? -1) ? first : second;
  }
  // Deletion wins a simultaneous edit. Compare the bytes only to break a tie.
  return (first.photo ?? '') <= (second.photo ?? '') ? first : second;
}

/** Field-level merge: editing a name offline cannot undo a photo change on another device. */
export function mergeIdentity(first: LearnerIdentity, second: LearnerIdentity): LearnerIdentity {
  const { name, avatarId, createdAt, editedAt } = preferredName(first, second);
  const { photo, photoEditedAt } = preferredPhoto(first, second);
  return { name, avatarId, createdAt, ...(editedAt !== undefined && { editedAt }),
    ...(photo && { photo }), ...(photoEditedAt !== undefined && { photoEditedAt }) };
}
