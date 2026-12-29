/** Hosts export a downsampled JPEG with metadata removed. Reject oversized frames in imported
 * backups before a decoder is asked to allocate pixels, even if the compressed file is tiny.
 * JavaScriptCore, QuickJS and Jint do not all provide atob, so read only the marker bytes.
 */
const alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/';

export function isProfilePhoto(photo: unknown): photo is string {
  if (typeof photo !== 'string' || photo.length > 128 * 1024 || photo.length % 4 !== 0
    || !photo.startsWith('/9j/') || !/^[A-Za-z0-9+/]+={0,2}$/.test(photo)) return false;

  const size = photo.length / 4 * 3 - (photo.endsWith('==') ? 2 : photo.endsWith('=') ? 1 : 0);
  const byte = (offset: number) => {
    const index = Math.floor(offset * 8 / 6);
    const pair = alphabet.indexOf(photo[index]) * 64 + alphabet.indexOf(photo[index + 1]);
    return (pair >> (4 - offset % 3 * 2)) & 255;
  };
  const uint16 = (offset: number) => byte(offset) * 256 + byte(offset + 1);
  if (size < 20 || uint16(size - 2) !== 0xffd9) return false;

  let hasFrame = false;
  let offset = 2;
  while (offset + 4 < size && byte(offset) === 0xff) {
    const marker = byte(offset + 1);
    if (marker === 0xda) return hasFrame; // Start of compressed pixels.
    const length = uint16(offset + 2);
    if (length < 2 || offset + 2 + length > size) return false;
    if (marker === 0xc0 || marker === 0xc1 || marker === 0xc2) {
      const height = uint16(offset + 5);
      const width = uint16(offset + 7);
      if (length < 8 || height !== width || width < 1 || width > 256) return false;
      hasFrame = true;
    }
    offset += length + 2;
  }
  return false;
}
