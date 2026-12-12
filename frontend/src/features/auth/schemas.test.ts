import { describe, expect, it } from 'vitest';

import { registerSchema } from './schemas';

const valid = { name: 'Olena', email: 'olena@example.com', password: 'a long enough one' };
const errorOf = (input: object) => registerSchema.safeParse({ ...valid, ...input }).error?.issues[0].message;

describe('registration rules', () => {
  it('accepts a valid registration', () => {
    expect(registerSchema.safeParse(valid).success).toBe(true);
  });

  it('applies the same limits as the API', () => {
    expect(errorOf({ name: 'O' })).toBe('name');
    expect(errorOf({ email: 'olena' })).toBe('email');
    expect(errorOf({ password: 'short' })).toBe('passwordShort');
  });

  it('limits the password in bytes, as bcrypt reads it', () => {
    // 40 two-byte characters are 80 bytes.
    expect(errorOf({ password: 'é'.repeat(40) })).toBe('passwordLong');
    expect(errorOf({ password: 'é'.repeat(36) })).toBeUndefined();
  });
});
