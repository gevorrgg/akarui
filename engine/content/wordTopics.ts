import { INTRODUCTORY_TOPICS, topic } from './introductoryTopics.ts';
import { TOPIC_CATALOGUE } from './topicCatalogue.generated.ts';

/** My Path and the independent library deliberately retain the same references and stable lesson IDs. */
export const TOPIC_SECTIONS = [...INTRODUCTORY_TOPICS, ...TOPIC_CATALOGUE.map(row => topic(...row))];
export const WORD_TOPICS = TOPIC_SECTIONS.flatMap(section => section.lessons);
