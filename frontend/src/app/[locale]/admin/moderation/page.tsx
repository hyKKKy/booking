import type { Metadata } from 'next';
import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { buttonVariants } from '@/components/ui/button';
import { EmptyState } from '@/components/ui/empty-state';
import { Pagination } from '@/components/ui/pagination';
import { SectionHeading } from '@/components/ui/section-heading';
import { requireAdmin } from '@/features/admin/access';
import { approveHotel, suspendHotel } from '@/features/admin/actions';
import { ModerationNav } from '@/features/admin/moderation-nav';
import { PartnerForm } from '@/features/extranet/partner-form';
import { first, type SearchParams } from '@/features/search/params';
import { Link, redirect } from '@/i18n/navigation';
import { getHotelsByStatus, type HotelStatus } from '@/lib/api/partner-queries';
import { signedInRead } from '@/lib/auth/session';
import { pageAfterEnd, parsePage } from '@/lib/page';
import { cn } from '@/lib/utils';

const PAGE_SIZE = 20;
const STATUSES: HotelStatus[] = ['PendingReview', 'Active', 'Suspended'];
const PATH = '/admin/moderation';

type Props = { params: Promise<{ locale: Locale }>; searchParams: Promise<SearchParams> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'admin' });
  return { title: t('title') };
}

export default async function ModerationPage({ params, searchParams }: Props) {
  const { locale } = await params;
  setRequestLocale(locale);
  await requireAdmin(locale, PATH);
  const query = await searchParams;
  const status = STATUSES.find((item) => item === first(query.status)) ?? 'PendingReview';
  const page = parsePage(first(query.page));
  const { items, totalCount } = await signedInRead(getHotelsByStatus(status, page, PAGE_SIZE), locale, PATH);
  const last = pageAfterEnd(page, totalCount, PAGE_SIZE);
  if (last) redirect({ href: { pathname: PATH, query: { status, page: last } }, locale });
  const t = await getTranslations('admin');
  const statusNames = await getTranslations('extranet.hotelStatus');

  return (
    <div className="mx-auto flex max-w-4xl flex-col gap-6 px-4 py-8 sm:px-6">
      <SectionHeading>{t('title')}</SectionHeading>
      <ModerationNav current="properties" />
      <nav aria-label={t('statuses')} className="label-caps flex flex-wrap gap-x-6 gap-y-2 border-b border-line">
        {STATUSES.map((item) => (
          <Link
            key={item}
            href={{ pathname: PATH, query: { status: item } }}
            aria-current={item === status ? 'page' : undefined}
            className={cn('-mb-px border-b-2 py-2', item === status ? 'border-gold text-ink' : 'border-transparent text-muted')}
          >
            {statusNames(item)}
          </Link>
        ))}
      </nav>

      {items.length === 0 ? (
        <EmptyState title={t('empty')} />
      ) : (
        <ul className="flex flex-col border border-ink">
          {items.map((hotel) => (
            <li key={hotel.id} className="flex flex-col gap-3 border-b border-line p-4 last:border-b-0">
              <div className="flex min-w-0 flex-col gap-1">
                <h2 className="text-xl break-words">{hotel.name}</h2>
                <p className="text-sm break-words text-muted">
                  {hotel.city}, {hotel.address}
                </p>
                {hotel.description && <p className="text-sm break-words whitespace-pre-line">{hotel.description}</p>}
              </div>
              <div className="flex flex-wrap items-start gap-4">
                {hotel.status !== 'Active' && (
                  <PartnerForm action={approveHotel} hidden={{ hotelId: hotel.id }} submitLabel={t('approve')} context={hotel.name} />
                )}
                <Link
                  href={`/extranet/properties/${hotel.id}/rooms`}
                  aria-label={`${t('open')}: ${hotel.name}`}
                  className={buttonVariants({ variant: 'link' })}
                >
                  {t('open')}
                </Link>
                {hotel.status !== 'Suspended' && (
                  <details className="ml-auto">
                    <summary className="label-caps cursor-pointer py-1">{t('suspend')}</summary>
                    <div className="flex flex-col gap-2 pt-2">
                      <p className="text-sm">{t('suspendNote')}</p>
                      <PartnerForm action={suspendHotel} hidden={{ hotelId: hotel.id }} submitLabel={t('suspendConfirm')} variant="secondary" />
                    </div>
                  </details>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}
      <Pagination page={page} pageCount={Math.ceil(totalCount / PAGE_SIZE)} pathname={PATH} query={{ status }} />
    </div>
  );
}
