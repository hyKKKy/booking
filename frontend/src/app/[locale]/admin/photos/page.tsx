import type { Metadata } from 'next';
import Image from 'next/image';
import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { EmptyState } from '@/components/ui/empty-state';
import { Pagination } from '@/components/ui/pagination';
import { SectionHeading } from '@/components/ui/section-heading';
import { requireAdmin } from '@/features/admin/access';
import { ModerationNav } from '@/features/admin/moderation-nav';
import { PartnerForm } from '@/features/extranet/partner-form';
import { approvePhoto, rejectPhoto } from '@/features/photos/actions';
import { first, type SearchParams } from '@/features/search/params';
import { redirect } from '@/i18n/navigation';
import { getPendingPhotos } from '@/lib/api/partner-queries';
import { signedInRead } from '@/lib/auth/session';
import { pageAfterEnd, parsePage } from '@/lib/page';
import { photoUrl } from '@/lib/photos';

const PAGE_SIZE = 20;
const PATH = '/admin/photos';

type Props = { params: Promise<{ locale: Locale }>; searchParams: Promise<SearchParams> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'admin' });
  return { title: t('photosTitle') };
}

export default async function PhotoModerationPage({ params, searchParams }: Props) {
  const { locale } = await params;
  setRequestLocale(locale);
  await requireAdmin(locale, PATH);
  const page = parsePage(first((await searchParams).page));
  const { items, totalCount } = await signedInRead(getPendingPhotos(page, PAGE_SIZE), locale, PATH);
  const last = pageAfterEnd(page, totalCount, PAGE_SIZE);
  if (last) redirect({ href: { pathname: PATH, query: { page: last } }, locale });
  const t = await getTranslations('admin');

  return (
    <div className="mx-auto flex max-w-4xl flex-col gap-6 px-4 py-8 sm:px-6">
      <SectionHeading>{t('photosTitle')}</SectionHeading>
      <ModerationNav current="photos" />

      {items.length === 0 ? (
        <EmptyState title={t('empty')} />
      ) : (
        <ul className="grid gap-4 sm:grid-cols-2">
          {items.map((photo) => {
            const target = { hotelId: photo.hotelId, photoId: photo.id };
            const context = `${photo.hotelName}, ${photo.city}`;

            return (
              <li key={photo.id} className="flex min-w-0 flex-col gap-3 border border-ink p-3">
                <a href={photoUrl(photo.hotelId, photo.id, 'large')} target="_blank" rel="noopener">
                  <Image
                    src={photoUrl(photo.hotelId, photo.id, 'thumbnail')}
                    alt={t('photoOf', { name: photo.hotelName })}
                    width={photo.width}
                    height={photo.height}
                    unoptimized
                    // Fetched at once: these requests do not refresh an access token that expires later.
                    loading="eager"
                    className="aspect-4/3 w-full object-cover"
                  />
                </a>
                <p className="break-words">
                  <strong className="font-display text-lg">{photo.hotelName}</strong>
                  <span className="block text-sm text-muted">{photo.city}</span>
                </p>
                <div className="flex flex-wrap gap-3">
                  <PartnerForm action={approvePhoto} hidden={target} submitLabel={t('approve')} context={context} />
                  <PartnerForm action={rejectPhoto} hidden={target} submitLabel={t('reject')} context={context} variant="secondary" />
                </div>
              </li>
            );
          })}
        </ul>
      )}
      <Pagination page={page} pageCount={Math.ceil(totalCount / PAGE_SIZE)} pathname={PATH} />
    </div>
  );
}
