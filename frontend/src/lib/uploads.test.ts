import { describe, expect, it } from 'vitest';

import { PHOTO_MAX_BYTES } from './photos';
import { isSameOrigin, uploadSizeStatus } from './uploads';

describe('isSameOrigin', () => {
  const headers = (entries: Record<string, string>) => new Headers(entries);

  it('accepts a request from this site, also behind a proxy', () => {
    expect(isSameOrigin(headers({ Origin: 'https://a.example', Host: 'a.example' }))).toBe(true);
    expect(isSameOrigin(headers({ Origin: 'https://a.example', Host: 'web:3000', 'X-Forwarded-Host': 'a.example' }))).toBe(true);
  });

  it('refuses another site, and a request that does not say where it came from', () => {
    expect(isSameOrigin(headers({ Origin: 'https://evil.example', Host: 'a.example' }))).toBe(false);
    expect(isSameOrigin(headers({ Origin: 'null', Host: 'a.example' }))).toBe(false);
    expect(isSameOrigin(headers({ Host: 'a.example' }))).toBe(false);
  });
});

describe('uploadSizeStatus', () => {
  it('lets a file of the largest allowed size through, with its form', () => {
    expect(uploadSizeStatus(String(PHOTO_MAX_BYTES + 500))).toBeNull();
  });

  it('refuses a larger body and one of unknown length', () => {
    expect(uploadSizeStatus(String(PHOTO_MAX_BYTES * 2))).toBe(413);
    expect(uploadSizeStatus(null)).toBe(411);
    expect(uploadSizeStatus('1e3')).toBe(411);
  });
});
