/**
 * Add the missing starter readings to voices-1 without replacing its release or
 * re-encoding any of its 12,276 clips. Both inputs use SpeechEncoder's specific
 * CAF layout: desc, pakt (24-byte summary + variable packet sizes), data.
 */
import { readFileSync } from 'node:fs';

const SUMMARY = 64;
const PACKET_SIZES = SUMMARY + 24;

function readRecording(bytes: Buffer) {
  const audioHeader = SUMMARY + Number(bytes.readBigUInt64BE(SUMMARY - 8));
  if (bytes.toString('ascii', SUMMARY - 12, SUMMARY - 8) !== 'pakt' ||
      bytes.toString('ascii', audioHeader, audioHeader + 4) !== 'data') {
    throw new Error('Unexpected SpeechEncoder layout');
  }
  return {
    description: bytes.subarray(0, SUMMARY - 8),
    framesPerPacket: bytes.readUInt32BE(40),
    packets: Number(bytes.readBigUInt64BE(SUMMARY)),
    frames: Number(bytes.readBigUInt64BE(SUMMARY + 8)),
    priming: bytes.readUInt32BE(SUMMARY + 16),
    remainder: bytes.readUInt32BE(SUMMARY + 20),
    sizes: bytes.subarray(PACKET_SIZES, audioHeader),
    // Skip the chunk header and its edit count.
    audio: bytes.subarray(audioHeader + 16),
  };
}

function extendRecording(original: Buffer, addition: Buffer): Buffer {
  const base = readRecording(original);
  const extra = readRecording(addition);
  if (!base.description.equals(extra.description) || base.priming !== extra.priming) {
    throw new Error('Both recordings must use the same Opus encoder settings');
  }

  // At the join, the previous end padding and the new decoder priming become
  // part of the timeline. The first new clip has its own silent pre-roll.
  const header = Buffer.from(original.subarray(0, PACKET_SIZES));
  header.writeBigUInt64BE(BigInt(24 + base.sizes.length + extra.sizes.length), SUMMARY - 8);
  header.writeBigUInt64BE(BigInt(base.packets + extra.packets), SUMMARY);
  header.writeBigUInt64BE(BigInt(base.packets * base.framesPerPacket + extra.frames), SUMMARY + 8);
  header.writeUInt32BE(extra.remainder, SUMMARY + 20);
  const audioHeader = Buffer.alloc(16);
  audioHeader.write('data');
  audioHeader.writeBigUInt64BE(BigInt(4 + base.audio.length + extra.audio.length), 4);
  return Buffer.concat([header, base.sizes, extra.sizes, audioHeader, base.audio, extra.audio]);
}

interface ClipIndex {
  sampleRate: number;
  clips: Record<string, [number, number]>;
}

/** The downloader verifies the source and result hashes, and never extends an already extended file. */
export function extendVoicePack(name: string, original: Buffer): Buffer {
  const addition = readFileSync(new URL('starter/' + name, import.meta.url));
  if (name.endsWith('.caf')) return extendRecording(original, addition);

  const base: ClipIndex = JSON.parse(original.toString());
  const extra: ClipIndex = JSON.parse(addition.toString());
  const encoding = readRecording(readFileSync(new URL('starter/' + name.replace('-index.json', '.caf'), import.meta.url)));
  const frames = Math.max(...Object.values(base.clips).map(([start, length]) => start + length));
  const offset = Math.ceil((frames + encoding.priming) / encoding.framesPerPacket) * encoding.framesPerPacket;
  if (base.sampleRate !== extra.sampleRate) throw new Error('Inconsistent speech sample rates');
  for (const [reading, [start, length]] of Object.entries(extra.clips)) {
    if (base.clips[reading]) throw new Error('Duplicate clip: ' + reading);
    base.clips[reading] = [offset + start, length];
  }
  return Buffer.from(JSON.stringify(base));
}
