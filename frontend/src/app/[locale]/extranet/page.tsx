import type { Metadata } from 'next';
import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { buttonVariants } from '@/components/ui/button';
import { EmptyState } from '@/components/ui/empty-state';
import { Pagination } from '@/components/ui/pagination';
import { SectionHeading } from '@/components/ui/section-heading';
import { StatusChip } from '@/features/extranet/status-chip';
import { first, type SearchParams } from '@/features/search/params';
import { Link, redirect } from '@/i18n/navigation';
import { getMyHotels } from '@/lib/api/partner-queries';
import { requireSession, signedInRead } from '@/lib/auth/session';
import { pageAfterEnd, parsePage } from '@/lib/page';

const PAGE_SIZE = 10;

type Props = { params: Promise<{ locale: Locale }>; searchParams: Promise<SearchParams> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'extranet' });
  return { title: t('title') };
}

export default async function MyHotelsPage({ params, searchParams }: Props) {
  const { locale } = await params;
  setRequestLocale(locale);
  await requireSession(locale, '/extranet');
  const page = parsePage(first((await searchParams).page));
  const { items, totalCount } = await signedInRead(getMyHotels(page, PAGE_SIZE), locale, '/extranet');
  const last = pageAfterEnd(page, totalCount, PAGE_SIZE);
  if (last) redirect({ href: { pathname: '/extranet', query: { page: last } }, locale });
  const t = await getTranslations('extranet');
  const add = (
    <Link href="/extranet/properties/new" className={buttonVariants({ variant: 'primary' })}>
      {t('add')}
    </Link>
  );

  return (
    <div className="mx-auto flex max-w-4xl flex-col gap-6 px-4 py-8 sm:px-6">
      <SectionHeading>{t('title')}</SectionHeading>
      {totalCount === 0 ? (
        <EmptyState title={t('empty')} action={add} />
      ) : (
        <>
          <ul className="flex flex-col border border-ink">
            {items.map((hotel) => (
              <li key={hotel.id} className="flex flex-wrap items-center justify-between gap-4 border-b border-line p-4 last:border-b-0">
                <div className="flex min-w-0 flex-col gap-1">
                  <p className="font-display text-xl break-words">{hotel.name}</p>
                  <p className="text-sm break-words text-muted">
                    {hotel.city}, {hotel.address}
                  </p>
                </div>
                <div className="ml-auto flex flex-wrap items-center gap-4">
                  <StatusChip status={hotel.status} />
                  <Link
                    href={`/extranet/properties/${hotel.id}/bookings`}
                    aria-label={`${t('open')}: ${hotel.name}`}
                    className={buttonVariants({ variant: 'secondary' })}
                  >
                    {t('open')}
                  </Link>
                </div>
              </li>
            ))}
          </ul>
          <Pagination page={page} pageCount={Math.ceil(totalCount / PAGE_SIZE)} pathname="/extranet" />
          <div>{add}</div>
        </>
      )}
    </div>
  );
}
