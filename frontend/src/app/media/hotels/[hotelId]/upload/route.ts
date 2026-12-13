import { apiBaseUrl } from '@/lib/api/base-url';
import { forwardedFor } from '@/lib/api/client-address';
import { getAccessToken } from '@/lib/auth/session';
import { isGuid } from '@/lib/guid';
import { isSameOrigin, uploadSizeStatus } from '@/lib/uploads';

const TIMEOUT_MS = 30_000;

/**
 * A photo upload. It is not a Server Action: those buffer the whole body and share one size limit, which
 * would let anyone send large bodies to the sign-in form too. Here the body is passed on as it arrives.
 */
export async function POST(request: Request, { params }: { params: Promise<{ hotelId: string }> }) {
  const { hotelId } = await params;
  if (!isGuid(hotelId)) return new Response(null, { status: 404 });
  // Server Actions check this themselves; a route handler has to do it.
  if (!isSameOrigin(request.headers)) return new Response(null, { status: 403 });

  const token = await getAccessToken();
  if (!token) return new Response(null, { status: 401 });

  const refused = uploadSizeStatus(request.headers.get('Content-Length'));
  if (refused || !request.body) return new Response(null, { status: refused ?? 400 });

  const response = await fetch(`${apiBaseUrl()}/api/hotels/${hotelId}/photos`, {
    method: 'POST',
    body: request.body,
    // Required by Node to send a stream.
    duplex: 'half',
    cache: 'no-store',
    signal: AbortSignal.timeout(TIMEOUT_MS),
    headers: {
      ...forwardedFor(request.headers),
      'Content-Type': request.headers.get('Content-Type') ?? '',
      'Content-Length': request.headers.get('Content-Length')!,
      Authorization: `Bearer ${token}`,
    },
  } as RequestInit).catch(() => null);

  // Only the status goes back: the form has its own translated messages.
  return new Response(null, { status: response?.status ?? 503 });
}
