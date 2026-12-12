import { describe, expect, it } from 'vitest';

import { loadMessages, namespaces } from './messages';

// "namespace.key" -> the names of its ICU arguments.
function flatten(value: unknown, prefix = ''): Record<string, string[]> {
  if (typeof value === 'string') {
    const names = [...value.matchAll(/\{(\w+)[,}]/g)].map((match) => match[1]);
    return { [prefix]: [...new Set(names)].sort() };
  }
  return Object.assign(
    {},
    ...Object.entries(value as object).map(([key, child]) => flatten(child, prefix ? `${prefix}.${key}` : key)),
  );
}

describe('translations', () => {
  it('have the same keys and arguments in both languages', async () => {
    const [uk, en] = await Promise.all([loadMessages('uk'), loadMessages('en')]);

    expect(Object.keys(uk)).toEqual([...namespaces]);
    expect(flatten(uk)).toEqual(flatten(en));
  });
});
