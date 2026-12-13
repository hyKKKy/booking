import { apiBaseUrl } from '@/lib/api/base-url';
import { forwardedFor } from '@/lib/api/client-address';
import { getAccessToken } from '@/lib/auth/session';
import { isGuid } from '@/lib/guid';
import { PHOTO_SIZES } from '@/lib/photos';

const TIMEOUT_MS = 10_000;

type Context = { params: Promise<{ hotelId: string; photoId: string; size: string }> };

/**
 * Photos come from the API, which decides who may see each one. The browser cannot call the API itself:
 * the token of a signed-in partner or admin is in a cookie only this server reads.
 */
export async function GET(request: Request, { params }: Context) {
  const { hotelId, photoId, size } = await params;
  // Only these exact shapes reach the API, so the address cannot be turned into another API path.
  if (!isGuid(hotelId) || !isGuid(photoId) || !PHOTO_SIZES.some((item) => item === size)) {
    return new Response(null, { status: 404 });
  }

  const token = await getAccessToken();
  const response = await fetch(`${apiBaseUrl()}/api/hotels/${hotelId}/photos/${photoId}/${size}`, {
    cache: 'no-store',
    signal: AbortSignal.timeout(TIMEOUT_MS),
    headers: { ...forwardedFor(request.headers), ...(token && { Authorization: `Bearer ${token}` }) },
  }).catch(() => null);
  if (!response?.ok) return new Response(null, { status: response?.status ?? 503 });

  return new Response(response.body, {
    headers: {
      'Content-Type': response.headers.get('Content-Type') ?? 'image/webp',
      // The API says whether everyone may see it, and so whether it may be kept.
      'Cache-Control': response.headers.get('Cache-Control') ?? 'private, no-store',
    },
  });
}
