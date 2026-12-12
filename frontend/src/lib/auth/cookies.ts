export const ACCESS_COOKIE = 'bp_at';
export const REFRESH_COOKIE = 'bp_rt';

const REFRESH_LIFETIME_SECONDS = 14 * 24 * 60 * 60;
// The access cookie disappears a little before the token expires, so it is refreshed in time.
const EXPIRY_MARGIN_SECONDS = 30;

export type Tokens = { accessToken: string; refreshToken: string; expiresIn: number };

const base = {
  httpOnly: true,
  sameSite: 'lax',
  secure: process.env.NODE_ENV === 'production',
  path: '/',
} as const;

export function sessionCookies({ accessToken, refreshToken, expiresIn }: Tokens) {
  return [
    { ...base, name: ACCESS_COOKIE, value: accessToken, maxAge: Math.max(expiresIn - EXPIRY_MARGIN_SECONDS, 1) },
    { ...base, name: REFRESH_COOKIE, value: refreshToken, maxAge: REFRESH_LIFETIME_SECONDS },
  ];
}
