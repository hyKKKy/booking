import type { Metadata } from 'next';
import type { Locale } from 'next-intl';
import { getFormatter, getTranslations, setRequestLocale } from 'next-intl/server';

import { EmptyState } from '@/components/ui/empty-state';
import { Pagination } from '@/components/ui/pagination';
import { SectionHeading } from '@/components/ui/section-heading';
import { requireAdmin } from '@/features/admin/access';
import { ModerationNav } from '@/features/admin/moderation-nav';
import { first, type SearchParams } from '@/features/search/params';
import { redirect } from '@/i18n/navigation';
import { getAuditEntries } from '@/lib/api/partner-queries';
import { signedInRead } from '@/lib/auth/session';
import { pageAfterEnd, parsePage } from '@/lib/page';

const PAGE_SIZE = 30;
const PATH = '/admin/audit';
// The marketplace's time zone, as on the bookings page.
const HOME_TIME_ZONE = 'Europe/Kyiv';

type Props = { params: Promise<{ locale: Locale }>; searchParams: Promise<SearchParams> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'admin.audit' });
  return { title: t('title'), robots: { index: false } };
}

export default async function AuditPage({ params, searchParams }: Props) {
  const { locale } = await params;
  setRequestLocale(locale);
  await requireAdmin(locale, PATH);
  const page = parsePage(first((await searchParams).page));
  const { items, totalCount } = await signedInRead(getAuditEntries(undefined, page, PAGE_SIZE), locale, PATH);
  const last = pageAfterEnd(page, totalCount, PAGE_SIZE);
  if (last) redirect({ href: { pathname: PATH, query: { page: last } }, locale });
  const t = await getTranslations('admin');
  const format = await getFormatter();
  // Actions come from the API as codes such as "booking.cancelled"; an unknown one is shown as it is.
  const actionNames = t.raw('audit.actions' as never) as Record<string, string>;

  return (
    <div className="mx-auto flex max-w-5xl flex-col gap-6 px-4 py-8 sm:px-6">
      <SectionHeading>{t('audit.title')}</SectionHeading>
      <ModerationNav current="audit" />
      {items.length === 0 ? (
        <EmptyState title={t('audit.empty')} />
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full min-w-[40rem] border border-ink text-left text-sm">
            <thead className="label-caps border-b border-ink">
              <tr>
                <th className="p-3">{t('audit.when')}</th>
                <th className="p-3">{t('audit.who')}</th>
                <th className="p-3">{t('audit.what')}</th>
                <th className="p-3">{t('audit.details')}</th>
              </tr>
            </thead>
            <tbody>
              {items.map((entry) => {
                return (
                  <tr key={entry.id} className="border-b border-line align-top last:border-b-0">
                    <td className="p-3 whitespace-nowrap">
                      {format.dateTime(new Date(entry.at), { dateStyle: 'medium', timeStyle: 'short', timeZone: HOME_TIME_ZONE })}
                    </td>
                    <td className="p-3 break-words">{entry.actorName ?? t('audit.system')}</td>
                    <td className="p-3">{actionNames[entry.action.replace('.', '_')] ?? entry.action}</td>
                    <td className="p-3 break-words text-muted">{entry.details}</td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
      <Pagination page={page} pageCount={Math.ceil(totalCount / PAGE_SIZE)} pathname={PATH} query={{}} />
    </div>
  );
}
