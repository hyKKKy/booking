import { describe, expect, it } from 'vitest';

import { safeReturnTo } from './return-to';

describe('safeReturnTo', () => {
  it('keeps a path inside the app, with its query', () => {
    expect(safeReturnTo('/checkout?guests=2')).toBe('/checkout?guests=2');
  });

  it.each(['https://evil.example', '//evil.example', '/\\evil.example', '/\t/evil.example', 'checkout', '', undefined, 5])(
    'refuses %o',
    (value) => {
      expect(safeReturnTo(value)).toBe('/');
    },
  );
});
