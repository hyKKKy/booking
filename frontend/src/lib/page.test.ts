import { describe, expect, it } from 'vitest';

import { pageAfterEnd, parsePage } from './page';

describe('parsePage', () => {
  it.each([undefined, '0', '-1', '1.5', 'two', '100001'])('reads %j as the first page', (value) => {
    expect(parsePage(value)).toBe(1);
  });
});

describe('pageAfterEnd', () => {
  it('sends a reader past the end to the last page', () => {
    expect(pageAfterEnd(2, 20, 20)).toBe(1);
  });

  it('leaves an existing page and an empty list alone', () => {
    expect(pageAfterEnd(2, 21, 20)).toBeNull();
    expect(pageAfterEnd(1, 0, 20)).toBeNull();
  });
});
