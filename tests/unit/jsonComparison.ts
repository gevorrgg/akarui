/**
 * Compares two JSON values the way the native apps compare the shared test vectors
 * (`JsonComparison` in Akarui.Shared.Tests): numbers may differ slightly in their last digits.
 *
 * Math functions such as `Math.pow` can round the last bit differently on different processors
 * (Apple Silicon and x86), so the same engine can write 0.02833680555902729 on one machine and
 * 0.0283368055590274 on another. Comparing the text exactly would fail on one of them.
 */

/** As in the description of spec/vectors/study-scenario.json. */
export const VECTOR_RELATIVE_TOLERANCE = 1e-9;

type JsonValue = null | boolean | number | string | JsonValue[] | { [name: string]: JsonValue };

/**
 * @param path Where in the document the two values are, for the message.
 * @returns A sentence that names the first difference, or null when the two are the same.
 */
export function findJsonDifference(expected: JsonValue, actual: JsonValue, path = 'document'): string | null {
  if (typeof expected === 'number' && typeof actual === 'number') {
    return findNumberDifference(expected, actual, path);
  }

  if (typeof expected === 'string' && typeof actual === 'string' && containsJson(expected)) {
    return findEmbeddedJsonDifference(expected, actual, path);
  }

  if (Array.isArray(expected) && Array.isArray(actual)) {
    return findArrayDifference(expected, actual, path);
  }

  if (isObject(expected) && isObject(actual)) {
    return findObjectDifference(expected, actual, path);
  }

  const isEqual = JSON.stringify(expected) === JSON.stringify(actual);

  return isEqual ? null : `${path}: expected ${JSON.stringify(expected)}, got ${JSON.stringify(actual)}`;
}

function findNumberDifference(expected: number, actual: number, path: string): string | null {
  const allowedDifference = VECTOR_RELATIVE_TOLERANCE * Math.max(Math.abs(expected), Math.abs(actual));
  const isClose = Math.abs(expected - actual) <= allowedDifference;

  return isClose ? null : `${path}: expected ${expected}, got ${actual}`;
}

function findArrayDifference(expected: JsonValue[], actual: JsonValue[], path: string): string | null {
  if (expected.length !== actual.length) {
    return `${path}: expected ${expected.length} items, got ${actual.length}`;
  }

  for (let index = 0; index < expected.length; index++) {
    const difference = findJsonDifference(expected[index], actual[index], `${path}[${index}]`);

    if (difference) {
      return difference;
    }
  }

  return null;
}

function findObjectDifference(expected: Record<string, JsonValue>, actual: Record<string, JsonValue>, path: string): string | null {
  const expectedNames = Object.keys(expected).sort();
  const actualNames = Object.keys(actual).sort();

  if (expectedNames.join() !== actualNames.join()) {
    return `${path}: expected the fields [${expectedNames.join(', ')}], got [${actualNames.join(', ')}]`;
  }

  for (const name of expectedNames) {
    const difference = findJsonDifference(expected[name], actual[name], `${path}.${name}`);

    if (difference) {
      return difference;
    }
  }

  return null;
}

/** A backup is JSON inside a string. Its numbers may differ in the last digit like any other. */
function findEmbeddedJsonDifference(expected: string, actual: string, path: string): string | null {
  if (!containsJson(actual)) {
    return `${path}: expected JSON text, got ${JSON.stringify(actual.slice(0, 80))}`;
  }

  return findJsonDifference(JSON.parse(expected), JSON.parse(actual), `${path} (embedded)`);
}

function containsJson(text: string): boolean {
  const looksLikeJson = text.startsWith('{') || text.startsWith('[');

  if (!looksLikeJson) {
    return false;
  }

  try {
    JSON.parse(text);

    return true;
  } catch {
    return false;
  }
}

function isObject(value: JsonValue): value is Record<string, JsonValue> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}
