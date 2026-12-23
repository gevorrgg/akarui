export type Skill = 'recognition' | 'meaning' | 'onyomi' | 'kunyomi' | 'writing' | 'listening' | 'vocabulary';

export const ALL_SKILLS: Skill[] = ['recognition', 'meaning', 'onyomi', 'kunyomi', 'writing', 'listening', 'vocabulary'];

export const SKILL_NAMES: Record<Skill, string> = {
  recognition: 'Recognition',
  meaning: 'Meaning',
  onyomi: "On'yomi",
  kunyomi: "Kun'yomi",
  writing: 'Writing',
  listening: 'Listening',
  vocabulary: 'Vocabulary',
};
