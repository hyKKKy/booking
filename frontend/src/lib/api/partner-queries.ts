import 'server-only';

import { cache } from 'react';

import { apiClient } from './client';
import { ApiError } from './errors';
import { toBooking, toPhoto, toRoomType, unwrap, type Booking, type Photo, type RoomType } from './queries';
import type { components } from './schema';

type Schemas = components['schemas'];

export type HotelStatus = 'Active' | 'PendingReview' | 'Suspended';
export type ManagedHotel = {
  id: string;
  name: string;
  city: string;
  address: string;
  description: string | null;
  timeZoneId: string;
  status: HotelStatus;
};
export type Room = { id: string; number: string; roomTypeId: string };
export type HotelBooking = Booking & { roomId: string | null; guestName: string | null; guestEmail: string | null };
export type Member = { userId: string; name: string; email: string; role: 'Owner' | 'Manager' };
export type CurrentUser = { id: string; name: string; email: string; emailConfirmed: boolean; isAdmin: boolean };

const ALL = 100;

function toHotel(dto: Schemas['HotelDto']): ManagedHotel {
  return {
    id: dto.id!,
    name: dto.name,
    city: dto.city,
    address: dto.address,
    description: dto.description ?? null,
    timeZoneId: dto.timeZoneId ?? 'UTC',
    // The document describes the enum as a number, but the API writes its name.
    status: dto.status as unknown as HotelStatus,
  };
}

function totalCount(response: Response, fallback: number) {
  return Number(response.headers.get('X-Total-Count') ?? fallback);
}

export const getCurrentUser = cache(async (): Promise<CurrentUser | null> => {
  const api = await apiClient();
  const dto = unwrap(await api.GET('/api/Auth/me'));
  return (
    dto && {
      id: dto.id!,
      name: dto.name,
      email: dto.email,
      emailConfirmed: dto.emailConfirmed === true,
      isAdmin: dto.role === 'Admin',
    }
  );
});

export async function getMyHotels(page: number, pageSize: number) {
  const api = await apiClient();
  const result = await api.GET('/api/Hotels/my', { params: { query: { Page: page, PageSize: pageSize } } });
  const items = (unwrap(result) ?? []).map(toHotel);
  return { items, totalCount: totalCount(result.response, items.length) };
}

/** For an admin: hotels of one moderation status. */
export async function getHotelsByStatus(status: HotelStatus, page: number, pageSize: number) {
  const api = await apiClient();
  const result = await api.GET('/api/Hotels', {
    params: { query: { status: status as unknown as Schemas['HotelStatus'], Page: page, PageSize: pageSize } },
  });
  const items = (unwrap(result) ?? []).map(toHotel);
  return { items, totalCount: totalCount(result.response, items.length) };
}

/** For an admin: the trail of who changed what, newest first; `action` narrows it to one kind. */
export async function getAuditEntries(action: string | undefined, page: number, pageSize: number) {
  const api = await apiClient();
  const result = await api.GET('/api/audit', { params: { query: { Action: action, Page: page, PageSize: pageSize } } });
  const items = unwrap(result) ?? [];
  return { items, totalCount: totalCount(result.response, items.length) };
}

export type QueuedPhoto = Photo & { hotelName: string; city: string };

/** For an admin: the photos waiting for review, oldest first. */
export async function getPendingPhotos(page: number, pageSize: number) {
  const api = await apiClient();
  const result = await api.GET('/api/photos', { params: { query: { Page: page, PageSize: pageSize } } });
  const items: QueuedPhoto[] = (unwrap(result) ?? []).map((dto) => ({
    ...toPhoto(dto),
    hotelName: dto.hotelName,
    city: dto.city,
  }));
  return { items, totalCount: totalCount(result.response, items.length) };
}

export const getManagedHotel = cache(async (id: string): Promise<ManagedHotel | null> => {
  const api = await apiClient();
  const dto = unwrap(await api.GET('/api/Hotels/{id}', { params: { path: { id } } }));
  return dto && toHotel(dto);
});

/**
 * Anyone may read an active hotel, so reading it proves nothing. Its bookings are only for members and
 * admins, which makes them the question to ask.
 */
export const canManageHotel = cache(async (hotelId: string) => {
  const api = await apiClient();
  const result = await api.GET('/api/hotels/{hotelId}/bookings', {
    // Guest details are not sent with an expired booking, so the question costs nobody their data.
    params: { path: { hotelId }, query: { status: 'Expired', PageSize: 1 } },
  });
  return unwrap(result) !== null;
});

export async function getRoomTypes(hotelId: string): Promise<RoomType[]> {
  const api = await apiClient();
  const result = await api.GET('/api/RoomTypes', { params: { query: { hotelId, PageSize: ALL } } });
  return (unwrap(result) ?? []).map(toRoomType);
}

export async function getRooms(hotelId: string): Promise<Room[]> {
  const api = await apiClient();
  const rooms: Room[] = [];
  // Read page by page: a hotel can have more rooms than one page holds.
  for (let page = 1; ; page++) {
    const result = await api.GET('/api/Rooms', { params: { query: { hotelId, Page: page, PageSize: ALL } } });
    const items = unwrap(result) ?? [];
    rooms.push(...items.map((dto) => ({ id: dto.id!, number: dto.number, roomTypeId: dto.roomTypeId! })));
    if (items.length === 0 || rooms.length >= totalCount(result.response, rooms.length)) return rooms;
  }
}

/** Nights of [from, to) whose price differs from the base price, as date -> price. */
export async function getPriceOverrides(roomTypeId: string, from: string, to: string) {
  const api = await apiClient();
  const result = await api.GET('/api/roomtypes/{roomTypeId}/prices', {
    params: { path: { roomTypeId }, query: { From: from, To: to } },
  });
  return new Map((unwrap(result) ?? []).map((night) => [night.date!, Number(night.price)]));
}

export async function getHotelBookings(hotelId: string, status: Booking['status'] | undefined, page: number, pageSize: number) {
  const api = await apiClient();
  const result = await api.GET('/api/hotels/{hotelId}/bookings', {
    params: { path: { hotelId }, query: { status, Page: page, PageSize: pageSize } },
  });
  const items: HotelBooking[] = (unwrap(result) ?? []).map((dto) => ({
    ...toBooking(dto),
    roomId: dto.roomId ?? null,
    guestName: dto.guestName ?? null,
    guestEmail: dto.guestEmail ?? null,
  }));
  return { items, totalCount: totalCount(result.response, items.length) };
}

export type Invitation = { id: string; email: string; role: Member['role']; expiresAt: string };

/** Open invitations of a hotel. Null when the caller may not see them. */
export async function getInvitations(hotelId: string): Promise<Invitation[] | null> {
  const api = await apiClient();
  const result = await api.GET('/api/hotels/{hotelId}/invitations', { params: { path: { hotelId } } });
  if (result.response.status === 403) return null;
  if (!result.data) throw new ApiError(result.response.status);
  return result.data.map((dto) => ({
    id: dto.id!,
    email: dto.email,
    role: dto.role as Member['role'],
    expiresAt: dto.expiresAt!,
  }));
}

export type InvitationPreview = { hotelName: string; city: string; role: Member['role']; expiresAt: string };

/** Null when the invitation is not for this account, has expired or never existed. */
export async function previewInvitation(token: string): Promise<InvitationPreview | null> {
  const api = await apiClient();
  const dto = unwrap(await api.POST('/api/invitations/preview', { body: { token } }));
  return dto && { hotelName: dto.hotelName, city: dto.city, role: dto.role as Member['role'], expiresAt: dto.expiresAt! };
}

/** Null when the caller may not see the team: only owners and admins may. */
export async function getMembers(hotelId: string): Promise<Member[] | null> {
  const api = await apiClient();
  const result = await api.GET('/api/hotels/{hotelId}/members', { params: { path: { hotelId } } });
  if (result.response.status === 403) return null;
  if (!result.data) throw new ApiError(result.response.status);
  return result.data.map((dto) => ({
    userId: dto.userId!,
    name: dto.name,
    email: dto.email,
    role: dto.role as Member['role'],
  }));
}
