'use server';

import { refresh } from 'next/cache';
import { getLocale } from 'next-intl/server';

import type { FormState } from '@/features/extranet/actions';
import { apiClient } from '@/lib/api/client';
import { errorKey, type ErrorKey } from '@/lib/api/errors';
import { redirectToLogin } from '@/lib/auth/session';
import { isGuid } from '@/lib/guid';
import { PHOTO_MAX_BYTES, PHOTO_TYPES } from '@/lib/photos';

async function outcome(response: Response, specific: Partial<Record<number, ErrorKey>> = {}): Promise<FormState> {
  if (response.status === 401) redirectToLogin(await getLocale(), '/extranet');
  // Also after a refusal: the list may have changed in the meantime.
  refresh();
  return response.ok ? { saved: true } : { error: errorKey(response.status, specific) };
}

export async function uploadPhoto(_: FormState, formData: FormData): Promise<FormState> {
  const hotelId = String(formData.get('hotelId'));
  const file = formData.get('file');
  if (!isGuid(hotelId)) return { error: 'unknown' };
  if (!(file instanceof File) || file.size === 0 || !PHOTO_TYPES.includes(file.type)) return { error: 'invalidPhoto' };
  if (file.size > PHOTO_MAX_BYTES) return { error: 'photoTooLarge' };

  const body = new FormData();
  body.set('file', file);
  const api = await apiClient();
  const { response } = await api.POST('/api/hotels/{hotelId}/photos', {
    params: { path: { hotelId } },
    // The document describes the file as a string; what is sent is the form built here.
    body: body as never,
    bodySerializer: () => body,
  });
  return outcome(response, { 400: 'invalidPhoto', 409: 'tooManyPhotos' });
}

export async function reorderPhotos(_: FormState, formData: FormData): Promise<FormState> {
  const hotelId = String(formData.get('hotelId'));
  const photoIds = String(formData.get('order')).split(',');
  if (!isGuid(hotelId) || !photoIds.every(isGuid)) return { error: 'unknown' };

  const api = await apiClient();
  const { response } = await api.PUT('/api/hotels/{hotelId}/photos/order', {
    params: { path: { hotelId } },
    body: { photoIds },
  });
  return outcome(response, { 409: 'photosChanged' });
}

export async function deletePhoto(_: FormState, formData: FormData): Promise<FormState> {
  const hotelId = String(formData.get('hotelId'));
  const photoId = String(formData.get('photoId'));
  if (!isGuid(hotelId) || !isGuid(photoId)) return { error: 'unknown' };

  const api = await apiClient();
  const { response } = await api.DELETE('/api/hotels/{hotelId}/photos/{photoId}', {
    params: { path: { hotelId, photoId } },
  });
  return outcome(response);
}

async function moderate(decision: 'approve' | 'reject', formData: FormData): Promise<FormState> {
  const hotelId = String(formData.get('hotelId'));
  const photoId = String(formData.get('photoId'));
  if (!isGuid(hotelId) || !isGuid(photoId)) return { error: 'unknown' };

  const api = await apiClient();
  const path =
    decision === 'approve'
      ? '/api/hotels/{hotelId}/photos/{photoId}/approve'
      : '/api/hotels/{hotelId}/photos/{photoId}/reject';
  const { response } = await api.POST(path, { params: { path: { hotelId, photoId } } });
  return outcome(response, { 409: 'alreadyDecided' });
}

export async function approvePhoto(_: FormState, formData: FormData) {
  return moderate('approve', formData);
}

export async function rejectPhoto(_: FormState, formData: FormData) {
  return moderate('reject', formData);
}
