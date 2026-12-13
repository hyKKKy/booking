import { isIP } from 'node:net';

/**
 * The visitor's address for the API, which would otherwise count its limits against this server.
 * X-Forwarded-For can be written by anyone, so only the entry added by our own proxies is used:
 * TRUSTED_PROXY_HOPS says how many of them stand in front of this server. Without one, nothing is sent.
 */
export function forwardedFor(
  incoming: Headers,
  hops: number = Number(process.env.TRUSTED_PROXY_HOPS ?? 0),
): Record<string, string> {
  if (!Number.isInteger(hops) || hops < 1) return {};

  const chain = incoming.get('x-forwarded-for')?.split(',') ?? [];
  const address = chain[chain.length - hops]?.trim();
  return address && isIP(address) ? { 'X-Forwarded-For': address } : {};
}
