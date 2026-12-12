import 'server-only';

import { getHotel, getRoomType } from '@/lib/api/queries';

/** A booking holds only the room type id. A suspended hotel is hidden, so both can be missing. */
export async function lookupProperty(roomTypeId: string) {
  const room = await getRoomType(roomTypeId);
  const hotel = room && (await getHotel(room.hotelId));
  return { room, hotel };
}
