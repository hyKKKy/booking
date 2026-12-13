import Image from 'next/image';
import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { EmptyState } from '@/components/ui/empty-state';
import { loadManagedHotel } from '@/features/extranet/access';
import { PartnerForm } from '@/features/extranet/partner-form';
import { PropertyShell } from '@/features/extranet/property-shell';
import { approvePhoto, deletePhoto, rejectPhoto, reorderPhotos } from '@/features/photos/actions';
import { PhotoStatusChip } from '@/features/photos/status-chip';
import { UploadForm } from '@/features/photos/upload-form';
import { getHotelPhotos } from '@/lib/api/queries';
import { signedInRead } from '@/lib/auth/session';
import { moved, photoUrl } from '@/lib/photos';

export default async function PhotosPage({ params }: { params: Promise<{ locale: Locale; id: string }> }) {
  const { locale, id } = await params;
  setRequestLocale(locale);
  const path = `/extranet/properties/${id}/photos`;
  const { hotel, user } = await loadManagedHotel(locale, id, path);
  const photos = await signedInRead(getHotelPhotos(id), locale, path);
  const t = await getTranslations('extranet.photos');

  const ids = photos.map((photo) => photo.id);
  // Guests see the first approved photo in this order.
  const coverId = photos.find((photo) => photo.status === 'Approved')?.id;
  const order = (from: number, to: number) => ({ hotelId: hotel.id, order: moved(ids, from, to).join(',') });

  return (
    <PropertyShell hotel={hotel} tab="photos">
      <p className="text-sm text-muted">{t('note')}</p>
      <UploadForm hotelId={hotel.id} />

      {photos.length === 0 ? (
        <EmptyState title={t('empty')} />
      ) : (
        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {photos.map((photo, index) => {
            const name = t('number', { number: index + 1 });
            const target = { hotelId: hotel.id, photoId: photo.id };

            return (
              <li key={photo.id} className="flex flex-col gap-3 border border-line p-3">
                <Image
                  src={photoUrl(hotel.id, photo.id, 'thumbnail')}
                  alt={name}
                  width={photo.width}
                  height={photo.height}
                  unoptimized
                  // Fetched at once: these requests do not refresh an access token that expires later.
                  loading="eager"
                  className="aspect-4/3 w-full object-cover"
                />
                <div className="flex flex-wrap items-center gap-2">
                  <PhotoStatusChip status={photo.status} />
                  {photo.id === coverId && <span className="label-caps text-gold-ink">{t('cover')}</span>}
                </div>
                <div className="flex flex-wrap items-start gap-3">
                  {index > 0 && (
                    <>
                      <PartnerForm action={reorderPhotos} hidden={order(index, 0)} submitLabel={t('first')} context={name} variant="secondary" />
                      <PartnerForm action={reorderPhotos} hidden={order(index, index - 1)} submitLabel={t('earlier')} context={name} variant="secondary" />
                    </>
                  )}
                  {index < photos.length - 1 && (
                    <PartnerForm action={reorderPhotos} hidden={order(index, index + 1)} submitLabel={t('later')} context={name} variant="secondary" />
                  )}
                  {user.isAdmin && photo.status !== 'Approved' && (
                    <PartnerForm action={approvePhoto} hidden={target} submitLabel={t('approve')} context={name} />
                  )}
                  {user.isAdmin && photo.status !== 'Rejected' && (
                    <PartnerForm action={rejectPhoto} hidden={target} submitLabel={t('reject')} context={name} variant="secondary" />
                  )}
                  <details>
                    <summary className="label-caps cursor-pointer py-3">{t('delete')}</summary>
                    <PartnerForm action={deletePhoto} hidden={target} submitLabel={t('deleteConfirm')} context={name} variant="secondary" />
                  </details>
                </div>
              </li>
            );
          })}
        </ul>
      )}
    </PropertyShell>
  );
}
