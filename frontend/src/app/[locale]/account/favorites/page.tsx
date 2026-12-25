import type { Metadata } from 'next';
import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { buttonVariants } from '@/components/ui/button';
import { EmptyState } from '@/components/ui/empty-state';
import { Pagination } from '@/components/ui/pagination';
import { SectionHeading } from '@/components/ui/section-heading';
import { first, type SearchParams } from '@/features/search/params';
import { Link, redirect } from '@/i18n/navigation';
import { getFavorites } from '@/lib/api/queries';
import { requireSession, signedInRead } from '@/lib/auth/session';
import { pageAfterEnd, parsePage } from '@/lib/page';

const PAGE_SIZE = 12;
const PATH = '/account/favorites';

type Props = { params: Promise<{ locale: Locale }>; searchParams: Promise<SearchParams> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'favorites' });
  return { title: t('title'), robots: { index: false } };
}

export default async function FavoritesPage({ params, searchParams }: Props) {
  const { locale } = await params;
  setRequestLocale(locale);
  await requireSession(locale, PATH);
  const page = parsePage(first((await searchParams).page));
  const { items, totalCount } = await signedInRead(getFavorites(page, PAGE_SIZE), locale, PATH);
  const last = pageAfterEnd(page, totalCount, PAGE_SIZE);
  if (last) redirect({ href: { pathname: PATH, query: { page: last } }, locale });
  const t = await getTranslations('favorites');

  return (
    <div className="mx-auto flex max-w-4xl flex-col gap-6 px-4 py-8 sm:px-6">
      <SectionHeading>{t('title')}</SectionHeading>
      {items.length === 0 ? (
        <EmptyState
          title={t('empty')}
          action={
            <Link href="/search" className={buttonVariants({ variant: 'primary' })}>
              {t('find')}
            </Link>
          }
        />
      ) : (
        <ul className="flex flex-col border border-ink">
          {items.map((hotel) => (
            <li key={hotel.id} className="flex flex-wrap items-center justify-between gap-3 border-b border-line p-4 last:border-b-0">
              <div className="flex min-w-0 flex-col gap-1">
                <h2 className="text-xl break-words">{hotel.name}</h2>
                <p className="text-sm break-words text-muted">
                  {hotel.city}, {hotel.address}
                </p>
              </div>
              <Link
                href={`/properties/${hotel.id}`}
                aria-label={`${t('open')}: ${hotel.name}`}
                className={buttonVariants({ variant: 'secondary' })}
              >
                {t('open')}
              </Link>
            </li>
          ))}
        </ul>
      )}
      <Pagination page={page} pageCount={Math.ceil(totalCount / PAGE_SIZE)} pathname={PATH} query={{}} />
    </div>
  );
}
