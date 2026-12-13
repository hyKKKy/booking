import { PHOTO_MAX_BYTES } from './photos';

/** The file plus the form around it, as the API counts it. */
const REQUEST_MAX_BYTES = PHOTO_MAX_BYTES + 64 * 1024;

/** Whether the request was made by a page of this site, judged the way Server Actions judge it. */
export function isSameOrigin(headers: Headers) {
  const origin = headers.get('Origin');
  const host = headers.get('X-Forwarded-Host') ?? headers.get('Host');
  return origin !== null && host !== null && URL.canParse(origin) && new URL(origin).host === host;
}

/** The status to refuse an upload with because of its size, or null to let it through. */
export function uploadSizeStatus(contentLength: string | null): 411 | 413 | null {
  if (contentLength === null || !/^\d+$/.test(contentLength)) return 411;
  return Number(contentLength) > REQUEST_MAX_BYTES ? 413 : null;
}
