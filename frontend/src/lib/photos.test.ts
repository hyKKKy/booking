import { describe, expect, it } from 'vitest';

import { moved, photoUrl } from './photos';

describe('moved', () => {
  it('moves an item to the front', () => {
    expect(moved(['a', 'b', 'c'], 2, 0)).toEqual(['c', 'a', 'b']);
  });

  it('swaps neighbours', () => {
    expect(moved(['a', 'b', 'c'], 1, 2)).toEqual(['a', 'c', 'b']);
  });

  it('leaves the list alone when the target is outside it', () => {
    expect(moved(['a', 'b'], 0, -1)).toEqual(['a', 'b']);
    expect(moved(['a', 'b'], 1, 2)).toEqual(['a', 'b']);
  });
});

describe('photoUrl', () => {
  it('points at this server, not at the API', () => {
    expect(photoUrl('h', 'p', 'thumbnail')).toBe('/media/hotels/h/p/thumbnail');
  });
});
