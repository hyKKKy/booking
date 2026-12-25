import { describe, expect, it } from 'vitest';

import { changeSchema, registerSchema, resetSchema } from './schemas';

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

describe('password reset and change rules', () => {
  const token = 'A'.repeat(64);

  it('applies the new-password rules to a reset', () => {
    expect(resetSchema.safeParse({ token, password: 'a long enough one' }).success).toBe(true);
    expect(resetSchema.safeParse({ token, password: 'short' }).error?.issues[0].message).toBe('passwordShort');
    expect(resetSchema.safeParse({ token: 'nope', password: 'a long enough one' }).success).toBe(false);
  });

  it('wants a different password on a change', () => {
    const same = changeSchema.safeParse({ currentPassword: 'a long enough one', newPassword: 'a long enough one' });
    expect(same.error?.issues[0]).toMatchObject({ message: 'passwordSame', path: ['newPassword'] });
    expect(changeSchema.safeParse({ currentPassword: 'old one', newPassword: 'a long enough one' }).success).toBe(true);
    expect(changeSchema.safeParse({ currentPassword: '', newPassword: 'a long enough one' }).error?.issues[0].message).toBe(
      'passwordRequired',
    );
  });
});
