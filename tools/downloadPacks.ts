/**
 * Downloads the finished content packs that are not kept in git, so that the apps can be built with
 * everything in them without making the packs (which needs VOICEVOX, or the reading sources and time):
 *
 *   npm run packs
 *   npm run packs -- --reading-only   (for work on the reading library alone)
 *
 *   content-packs/speech    both natural voices, voices-1 plus the recorded starter words from tools/speech/starter
 *   content-packs/reading   a verified local source build, otherwise the published reading-1 library
 *
 * Each file is checked against its SHA-256 before it is kept; files already in place and intact are
 * not downloaded again.
 */
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, renameSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { extendVoicePack } from './speech/extendPack.ts';

const RELEASES = 'https://github.com/gevorrgg/akarui/releases/download';

interface PackFile {
  release: string;
  folder: string;
  name: string;
  sha256: string;
  withStarterWords?: string;
}

/** The releases' files and their SHA-256. */
const PACK_FILES: PackFile[] = [
  {
    release: 'voices-1', folder: 'content-packs/speech', name: 'akarui-speech-female.caf',
    sha256: 'fa43af6f19c65ed7ec0cf55a8b29d747520806170c5d32b746084910aaf988c5',
    withStarterWords: '91226cc007014ec3272163dae5d7ac1fd1d2f4f3bc19856e9c164185b6e9a7e9',
  },
  {
    release: 'voices-1', folder: 'content-packs/speech', name: 'akarui-speech-female-index.json',
    sha256: '6724e188d686acb0f32e841ccd1f851de5a01f85a9088c609305f004b5cf03f0',
    withStarterWords: '7bc8333c445619580e36106269ebfe3f834b41eec53ffbea1619a4bbbf98a61c',
  },
  {
    release: 'voices-1', folder: 'content-packs/speech', name: 'akarui-speech-male.caf',
    sha256: '634aa9049564c0aee528e9f64a20ba3dab34bd18d0ea41fa0c647a96e272254f',
    withStarterWords: '770dade68b00c2dd97f424e9460f7acdf2430956e828c752da3c0aed32f1e595',
  },
  {
    release: 'voices-1', folder: 'content-packs/speech', name: 'akarui-speech-male-index.json',
    sha256: 'e79985c97a186bbff4551e7085e05102e1f54ceadb1300f59440f6c3b7b334e6',
    withStarterWords: '61a4d6fc37f5a2f728164dae48f054e348f384241f1ba9e5ec65adf885586a2d',
  },
  { release: 'reading-1', folder: 'content-packs/reading', name: 'akarui-reading.sqlite', sha256: '77eb2ed9ecbdda048d4af8adcacad5a13150dd0099f77760adedaa48f4650656' },
];

function sha256(bytes: Uint8Array): string {
  return createHash('sha256').update(bytes).digest('hex');
}

async function fetchPack(release: string, name: string): Promise<Buffer> {
  console.log(`${name}: downloading`);
  const response = await fetch(`${RELEASES}/${release}/${name}`);
  if (!response.ok) throw new Error(`${name}: the release answered ${response.status}.`);
  return Buffer.from(await response.arrayBuffer());
}

/** Only trust a local build when both its report and the pack are intact. */
function verifiedReadingBuild(folder: string, localHash: string | null): boolean {
  const report = join(folder, 'build-report.json');
  if (!localHash || !existsSync(report)) return false;
  try {
    const build: { packSha256?: string } = JSON.parse(readFileSync(report, 'utf8'));
    return build.packSha256 === localHash;
  } catch {
    console.warn('Could not verify the local reading build report.');
    return false;
  }
}

async function download({ release, folder, name, sha256: expectedHash, withStarterWords }: PackFile): Promise<void> {
  const file = join(folder, name);
  const local = existsSync(file) ? readFileSync(file) : null;
  const localHash = local && sha256(local);
  if (release === 'reading-1') {
    if (verifiedReadingBuild(folder, localHash)) {
      console.log(`${name}: verified local reading build`);
      return;
    }
    console.warn(
      'WARNING: using the legacy reading-1 library. It lacks the new passage translations, contextual forms, ' +
      'inline hiragana editions and long beginner texts. To include them, run npm run reading:acquire once, then npm run reading before packaging.',
    );
  }
  if (localHash === (withStarterWords ?? expectedHash)) {
    console.log(`${name}: already here`);
    return;
  }

  // An existing voices-1 download can be upgraded in place without a network connection.
  let bytes = local && localHash === expectedHash ? local : await fetchPack(release, name);
  if (sha256(bytes) !== expectedHash) {
    throw new Error(`${name}: the download is damaged (its SHA-256 differs). Try again.`);
  }
  if (withStarterWords) {
    bytes = extendVoicePack(name, bytes);
    if (sha256(bytes) !== withStarterWords) throw new Error(`${name}: incorrect starter word supplement.`);
    console.log(`${name}: added starter words`);
  }

  // Written under another name first, so that a stopped download leaves no half file.
  mkdirSync(folder, { recursive: true });
  writeFileSync(`${file}.partial`, bytes);
  renameSync(`${file}.partial`, file);
}

for (const packFile of PACK_FILES) {
  if (process.argv.includes('--reading-only') && packFile.folder !== 'content-packs/reading') continue;
  await download(packFile);
}
