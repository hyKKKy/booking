import { z } from 'zod';

// Mirrors the API's limits (Common/ValidationLimits.cs); messages are keys of auth.errors.
export const loginSchema = z.object({
  email: z.string().trim().min(1, 'email').max(254, 'email'),
  password: z.string().min(1, 'passwordRequired').max(128, 'passwordLong'),
});

// The API's tokens: 32 random bytes as hex.
export const confirmationToken = z.string().regex(/^[0-9A-F]{64}$/);

export const registerSchema = z.object({
  name: z.string().trim().min(2, 'name').max(100, 'name'),
  email: z.string().trim().max(254, 'email').pipe(z.email('email')),
  password: z
    .string()
    // Counted as the API counts: characters for the minimum, UTF-8 bytes for bcrypt's maximum.
    .refine((value) => [...value].length >= 8, 'passwordShort')
    .refine((value) => new TextEncoder().encode(value).length <= 72, 'passwordLong'),
});

export type AuthErrorKey = 'name' | 'email' | 'passwordRequired' | 'passwordShort' | 'passwordLong' | 'passwordRejected';
