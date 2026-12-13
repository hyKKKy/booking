import { describe, expect, it } from 'vitest';

import { forwardedFor } from './client-address';

const incoming = (value: string) => new Headers({ 'X-Forwarded-For': value });

describe('forwardedFor', () => {
  it('sends nothing without a trusted proxy, whatever the visitor claims', () => {
    expect(forwardedFor(incoming('203.0.113.9'), 0)).toEqual({});
  });

  it('takes the entry our proxy added, not the ones written before it', () => {
    expect(forwardedFor(incoming('10.9.9.9, 203.0.113.9'), 1)).toEqual({ 'X-Forwarded-For': '203.0.113.9' });
    expect(forwardedFor(incoming('10.9.9.9, 203.0.113.9, 192.0.2.1'), 2)).toEqual({ 'X-Forwarded-For': '203.0.113.9' });
  });

  it.each([
    ['a chain shorter than the proxies', '203.0.113.9', 2],
    ['something that is not an address', 'unknown', 1],
    ['a setting that is not a number', '203.0.113.9', Number.NaN],
  ])('sends nothing for %s', (_, value, hops) => {
    expect(forwardedFor(incoming(value), hops)).toEqual({});
  });
});
