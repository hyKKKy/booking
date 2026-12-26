import 'server-only';

import { cache } from 'react';

import type { Search } from '@/features/search/params';

import { apiClient } from './client';
import { ApiError } from './errors';
import type { components } from './schema';

// The OpenAPI document marks most response fields optional and numbers as "number | string".
// The API always sends them, so they are narrowed here, in one place.
type Schemas = components['schemas'];

export type BookingStatus = Schemas['Status'];
export type PaymentStatus = Schemas['PaymentStatus'];

export type Night = { date: string; price: number };
export type RoomOffer = {
  roomTypeId: string;
  roomTypeName: string;
  capacity: number;
  description: string | null;
  hotelId: string;
  hotelName: string;
  city: string;
  address: string;
  availableRooms: number;
  totalPrice: number;
  nights: Night[];
  coverPhotoId: string | null;
  reviewCount: number;
  averageRating: number | null;
};
export type Hotel = { id: string; name: string; city: string; address: string; description: string | null; timeZoneId: string };
export type RoomType = {
  id: string;
  hotelId: string;
  name: string;
  capacity: number;
  basePrice: number;
  description: string | null;
};
export type Booking = {
  id: string;
  roomTypeId: string;
  checkIn: string;
  checkOut: string;
  status: BookingStatus;
  totalPrice: number;
  createdAt: string;
  holdExpiresAt: string | null;
};
export type Payment = { status: PaymentStatus; amount: number; checkoutUrl: string | null };

function toOffer(dto: Schemas['RoomTypeSearchResultDto']): RoomOffer {
  return {
    roomTypeId: dto.roomTypeId!,
    roomTypeName: dto.roomTypeName,
    capacity: Number(dto.capacity),
    description: dto.description ?? null,
    hotelId: dto.hotelId!,
    hotelName: dto.hotelName,
    city: dto.city,
    address: dto.address,
    availableRooms: Number(dto.availableRooms),
    totalPrice: Number(dto.totalPrice),
    nights: dto.nights.map((night) => ({ date: night.date!, price: Number(night.price) })),
    coverPhotoId: dto.coverPhotoId ?? null,
    reviewCount: Number(dto.reviewCount),
    averageRating: dto.averageRating == null ? null : Number(dto.averageRating),
  };
}

export function toBooking(dto: Schemas['BookingDto']): Booking {
  return {
    id: dto.id!,
    roomTypeId: dto.roomTypeId!,
    checkIn: dto.checkIn!,
    checkOut: dto.checkOut!,
    status: dto.status!,
    totalPrice: Number(dto.totalPrice),
    createdAt: dto.createdAt!,
    holdExpiresAt: dto.holdExpiresAt ?? null,
  };
}

/** Returns the data, or null for "not found"; any other failure is thrown. */
export function unwrap<T>({ data, response }: { data?: T; response: Response }): T | null {
  if (response.status === 404) return null;
  if (!response.ok || data === undefined) throw new ApiError(response.status);
  return data;
}

export async function searchRooms({ city, checkIn, checkOut, guests }: Search): Promise<RoomOffer[]> {
  const api = await apiClient();
  const result = await api.GET('/api/Search/room-types', {
    params: { query: { City: city, CheckIn: checkIn, CheckOut: checkOut, Guests: guests } },
  });
  return (unwrap(result) ?? []).map(toOffer);
}

export const getHotel = cache(async (id: string): Promise<Hotel | null> => {
  const api = await apiClient();
  const dto = unwrap(await api.GET('/api/Hotels/{id}', { params: { path: { id } } }));
  return (
    dto && {
      id: dto.id!,
      name: dto.name,
      city: dto.city,
      address: dto.address,
      description: dto.description ?? null,
      timeZoneId: dto.timeZoneId ?? 'UTC',
    }
  );
});

export function toRoomType(dto: Schemas['RoomTypeDto']): RoomType {
  return {
    id: dto.id!,
    hotelId: dto.hotelId!,
    name: dto.name,
    capacity: Number(dto.capacity),
    basePrice: Number(dto.basePrice),
    description: dto.description ?? null,
  };
}

export const getRoomType = cache(async (id: string): Promise<RoomType | null> => {
  const api = await apiClient();
  const dto = unwrap(await api.GET('/api/RoomTypes/{id}', { params: { path: { id } } }));
  return dto && toRoomType(dto);
});

export async function getHotelRoomTypes(hotelId: string): Promise<RoomType[]> {
  const api = await apiClient();
  const result = await api.GET('/api/RoomTypes', { params: { query: { hotelId, PageSize: 100 } } });
  return (unwrap(result) ?? []).map(toRoomType);
}

export type PhotoStatus = 'Pending' | 'Approved' | 'Rejected';
export type Photo = { id: string; hotelId: string; status: PhotoStatus; width: number; height: number };

export function toPhoto(dto: Schemas['HotelPhotoDto']): Photo {
  return {
    id: dto.id!,
    hotelId: dto.hotelId!,
    // The document describes the enum as a number, but the API writes its name.
    status: dto.status as unknown as PhotoStatus,
    width: Number(dto.width),
    height: Number(dto.height),
  };
}

/** In the hotel's order. Its team and admins also get the photos that are not approved. */
export async function getHotelPhotos(hotelId: string): Promise<Photo[]> {
  const api = await apiClient();
  const result = await api.GET('/api/hotels/{hotelId}/photos', { params: { path: { hotelId } } });
  return (unwrap(result) ?? []).map(toPhoto);
}

/** Saved properties of the signed-in guest, newest first. Suspended ones are left out by the API. */
export async function getFavorites(page: number, pageSize: number) {
  const api = await apiClient();
  const result = await api.GET('/api/favorites', { params: { query: { Page: page, PageSize: pageSize } } });
  const items: Hotel[] = (unwrap(result) ?? []).map((dto) => ({
    id: dto.id!,
    name: dto.name!,
    city: dto.city!,
    address: dto.address!,
    description: dto.description ?? null,
    timeZoneId: dto.timeZoneId ?? 'UTC',
  }));
  return { items, totalCount: Number(result.response.headers.get('X-Total-Count') ?? items.length) };
}

/** Whether the signed-in guest has saved the hotel. False when nobody is signed in. */
export async function isFavorite(hotelId: string): Promise<boolean> {
  const api = await apiClient();
  const { response } = await api.GET('/api/favorites/{hotelId}', { params: { path: { hotelId } } });
  return response.status === 204;
}

export type Review = { id: string; rating: number; comment: string | null; createdAt: string; authorName: string };
export type ReviewSummary = { count: number; average: number | null };

function toReview(dto: Schemas['ReviewDto']): Review {
  return {
    id: dto.id!,
    rating: Number(dto.rating),
    comment: dto.comment ?? null,
    createdAt: dto.createdAt!,
    authorName: dto.authorName!,
  };
}

/** What the public sees of a hotel's reviews: how many and the average. Null when the hotel is not public. */
export async function getReviewSummary(hotelId: string): Promise<ReviewSummary | null> {
  const api = await apiClient();
  const dto = unwrap(await api.GET('/api/hotels/{hotelId}/reviews/summary', { params: { path: { hotelId } } }));
  return dto && { count: Number(dto.count), average: dto.average == null ? null : Number(dto.average) };
}

/** Newest first. */
export async function getHotelReviews(hotelId: string, page: number, pageSize: number) {
  const api = await apiClient();
  const result = await api.GET('/api/hotels/{hotelId}/reviews', {
    params: { path: { hotelId }, query: { Page: page, PageSize: pageSize } },
  });
  return (unwrap(result) ?? []).map(toReview);
}

/** The signed-in guest's review of one of their bookings, if they wrote one. */
export async function getMyReview(bookingId: string): Promise<Review | null> {
  const api = await apiClient();
  const dto = unwrap(await api.GET('/api/bookings/{bookingId}/review', { params: { path: { bookingId } } }));
  return dto && toReview(dto);
}

export async function getBooking(id: string): Promise<Booking | null> {
  const api = await apiClient();
  const dto = unwrap(await api.GET('/api/Bookings/{id}', { params: { path: { id } } }));
  return dto && toBooking(dto);
}

export async function getMyBookings(page: number, pageSize: number) {
  const api = await apiClient();
  const result = await api.GET('/api/Bookings/my', { params: { query: { Page: page, PageSize: pageSize } } });
  const items = (unwrap(result) ?? []).map(toBooking);
  return { items, totalCount: Number(result.response.headers.get('X-Total-Count') ?? items.length) };
}

export async function getPayment(bookingId: string): Promise<Payment | null> {
  const api = await apiClient();
  const dto = unwrap(await api.GET('/api/bookings/{bookingId}/payment', { params: { path: { bookingId } } }));
  return dto && { status: dto.status!, amount: Number(dto.amount), checkoutUrl: dto.checkoutUrl ?? null };
}
