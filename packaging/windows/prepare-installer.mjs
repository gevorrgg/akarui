/**
 * Check a self-contained Windows publish and enumerate exactly what Setup owns.
 * Run NSIS and WiX in the parent of Akarui/ after both manifests are ready.
 */
import { copyFileSync, readFileSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { prepareMsi } from './prepare-msi.mjs';

const [buildFolder, architecture, version] = process.argv.slice(2);
if (!buildFolder || !['arm64', 'x64'].includes(architecture) || !/^\d+\.\d+\.\d+$/.test(version)) {
  throw new Error('Usage: node packaging/windows/prepare-installer.mjs BUILD_FOLDER x64|arm64 VERSION');
}
const output = resolve(buildFolder);
const publish = join(output, 'Akarui');

function checkRelease() {
  const application = readFileSync(join(publish, 'Akarui.exe'));
  const header = application.readUInt32LE(0x3c);
  const machine = architecture === 'x64' ? 0x8664 : 0xaa64;
  if (application.readUInt32LE(header) !== 0x4550 || application.readUInt16LE(header + 4) !== machine) {
    throw new Error('Akarui.exe is not a Windows ' + architecture + ' application.');
  }
  const dependencies = JSON.parse(readFileSync(join(publish, 'Akarui.deps.json'), 'utf8'));
  if (!dependencies.libraries['Akarui/' + version]) throw new Error('Publish version does not match ' + version);

  const required = ['Akarui.dll', 'Akarui.pri', 'coreclr.dll', 'Assets/Akarui.ico', 'Engine/akarui-engine.js',
    'Content/akarui-reading.sqlite', 'Speech/akarui-speech-female.caf', 'Speech/akarui-speech-male.caf',
    'Speech/akarui-speech-female-index.json', 'Speech/akarui-speech-male-index.json'];
  for (const file of required) {
    const entry = statSync(join(publish, file));
    if (!entry.isFile() || !entry.size) throw new Error('Incomplete release: ' + file);
  }
}

/** Remove children first. Leave unrelated files and nonempty directories alone. */
function removalCommands(directory, prefix = '$INSTDIR') {
  const commands = [];
  for (const entry of readdirSync(directory, { withFileTypes: true })) {
    if (/["$\r\n\\*?]/.test(entry.name)) throw new Error('Invalid installer filename: ' + entry.name);
    const target = prefix + '\\' + entry.name;
    if (entry.isDirectory()) {
      commands.push(...removalCommands(join(directory, entry.name), target), 'RMDir "' + target + '"');
    } else if (entry.isFile()) {
      // The launcher is removed first, before touching any other installed files.
      if (target !== '$INSTDIR\\Akarui.exe') {
        commands.push('Push "' + target + '"', 'Call un.DeleteInstalledFile');
      }
    } else {
      throw new Error('The publish folder must contain only files and directories: ' + target);
    }
  }
  return commands;
}

checkRelease();
const commands = removalCommands(publish);
writeFileSync(join(output, 'RemoveFiles.nsh'), '\uFEFF' + commands.join('\n') + '\n');
writeFileSync(join(output, 'Release.nsh'), '!define ARCH ' + architecture + '\n!define VERSION ' + version + '\n');
copyFileSync(new URL('Installer.nsi', import.meta.url), join(output, 'Installer.nsi'));
prepareMsi(output, publish, architecture);
