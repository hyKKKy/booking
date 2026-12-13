export const PHOTO_SIZES = ['large', 'thumbnail'] as const;

export type PhotoSize = (typeof PHOTO_SIZES)[number];

/** The same limits as the API's, to tell the person before a large file is sent. */
export const PHOTO_MAX_BYTES = 8 * 1024 * 1024;
export const PHOTO_TYPES = ['image/jpeg', 'image/png', 'image/webp'];

export function photoUrl(hotelId: string, photoId: string, size: PhotoSize) {
  return `/media/hotels/${hotelId}/${photoId}/${size}`;
}

/** The list with one item moved, or the same list when it cannot move there. */
export function moved<T>(items: readonly T[], from: number, to: number): T[] {
  const result = [...items];
  if (from < 0 || from >= items.length || to < 0 || to >= items.length) return result;
  result.splice(to, 0, ...result.splice(from, 1));
  return result;
}
