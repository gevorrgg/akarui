/** Generate WiX components for exactly the same checked publish tree as Setup. */
import { createHash } from 'node:crypto';
import { copyFileSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

// Private UUID namespace. Renaming or reordering an unrelated file must never
// change the component identity Windows Installer uses for repair and upgrades.
const namespace = Buffer.from('896fc121f58f4a09ad903fe172bebc10', 'hex');

function componentIdentity(architecture, relativePath) {
  const name = architecture + '/' + relativePath.toLowerCase();
  const bytes = createHash('sha1').update(namespace).update(name).digest().subarray(0, 16);
  bytes[6] = (bytes[6] & 0x0f) | 0x50;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  const id = bytes.toString('hex');
  const guid = id.replace(/^(.{8})(.{4})(.{4})(.{4})(.{12})$/, '$1-$2-$3-$4-$5');
  return { id, guid };
}

function xmlAttribute(value) {
  return value.replaceAll('&', '&amp;').replaceAll('"', '&quot;').replaceAll('<', '&lt;').replaceAll('>', '&gt;');
}

/** User-profile components use per-user registry key paths, not machine-wide file key paths. */
function payloadFragment(publish, architecture) {
  const directories = [];
  const components = [];
  const removeEmptyDirectories = [];
  const visit = (relativePath, directory) => {
    const entries = readdirSync(join(publish, relativePath), { withFileTypes: true });
    for (const entry of entries) {
      const filename = relativePath + entry.name;
      const { id, guid } = componentIdentity(architecture, filename);
      if (entry.isDirectory()) {
        directories.push(`<Directory Id="D${id}" Name="${xmlAttribute(entry.name)}">`);
        visit(filename + '/', 'D' + id);
        directories.push('</Directory>');
        removeEmptyDirectories.push(`<RemoveFolder Id="R${id}" Directory="D${id}" On="uninstall" />`);
        continue;
      }
      const source = xmlAttribute(filename.replaceAll('/', '\\'));
      components.push(`<Component Id="C${id}" Directory="${directory}" Guid="${guid}">
        <File Id="F${id}" Source="Akarui\\${source}" />
        <RegistryValue Root="HKCU" Key="Software\\Akarui\\Installer\\Components" Name="C${id}"
                       Type="integer" Value="1" KeyPath="yes" />
      </Component>`);
    }
  };
  visit('', 'INSTALLFOLDER');
  components.push(`<Component Id="PayloadFolders" Directory="INSTALLFOLDER" Guid="0B58D8FC-A4EF-4D97-939A-C1BD85EFA026">
    <RegistryValue Root="HKCU" Key="Software\\Akarui\\Installer" Name="Folders" Type="integer" Value="1" KeyPath="yes" />
    ${removeEmptyDirectories.join('\n')}
  </Component>`);
  return `<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">
  <Fragment>
    <DirectoryRef Id="INSTALLFOLDER">${directories.join('\n')}</DirectoryRef>
    <ComponentGroup Id="PublishedFiles">${components.join('\n')}</ComponentGroup>
  </Fragment>
</Wix>\n`;
}

/** The MSI welcome dialog displays the repository license, not WiX's sample agreement. */
function licenseRtf() {
  const license = readFileSync(new URL('../../LICENSE.md', import.meta.url), 'utf8');
  const text = license.replace(/[{}\\]/g, '\\$&').replace(/\r?\n/g, '\\par\n')
    .replace(/[^\x00-\x7f]/g, character => '\\u' + (character.charCodeAt(0) << 16 >> 16) + '?');
  return '{\\rtf1\\ansi{\\fonttbl{\\f0 Segoe UI;}}\\f0\\fs18 ' + text + '}';
}

export function prepareMsi(output, publish, architecture) {
  copyFileSync(new URL('Installer.wxs', import.meta.url), join(output, 'Installer.wxs'));
  writeFileSync(join(output, 'Payload.wxs'), payloadFragment(publish, architecture));
  writeFileSync(join(output, 'License.rtf'), licenseRtf());
}
