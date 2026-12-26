import type { Metadata } from 'next';
import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { Button, buttonVariants } from '@/components/ui/button';
import { EmptyState } from '@/components/ui/empty-state';
import { Field } from '@/components/ui/field';
import { Notice } from '@/components/ui/notice';
import { Pagination } from '@/components/ui/pagination';
import { parseSearch, stayQuery, type Search, type SearchParams } from '@/features/search/params';
import { ResultCard } from '@/features/search/result-card';
import { applyView, parseView, type View } from '@/features/search/results';
import { SearchForm } from '@/features/search/search-form';
import { Link } from '@/i18n/navigation';
import { ApiError, errorKey, type ErrorKey } from '@/lib/api/errors';
import { searchRooms, type RoomOffer } from '@/lib/api/queries';
import { nightsBetween } from '@/lib/dates';

type Props = { params: Promise<{ locale: Locale }>; searchParams: Promise<SearchParams> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'search' });
  return { title: t('metaTitle') };
}

async function load(search: Search): Promise<{ offers: RoomOffer[] } | { error: ErrorKey }> {
  try {
    return { offers: await searchRooms(search) };
  } catch (error) {
    // Too many searches is expected and worth naming; other failures also keep the form on screen.
    return { error: error instanceof ApiError ? errorKey(error.status) : 'unavailable' };
  }
}

export default async function SearchPage({ params, searchParams }: Props) {
  const { locale } = await params;
  setRequestLocale(locale);
  const query = await searchParams;
  const parsed = parseSearch(query);
  const t = await getTranslations('search');
  const errors = await getTranslations('errors');

  const search = parsed && 'search' in parsed ? parsed.search : null;
  const result = search ? await load(search) : null;

  return (
    <div className="mx-auto flex max-w-6xl flex-col gap-8 px-4 py-8 sm:px-6">
      <SearchForm defaults={search ?? {}} />
      {parsed && 'error' in parsed && <Notice tone="error">{t(`errors.${parsed.error}`)}</Notice>}
      {!parsed && <EmptyState title={t('start')} />}
      {result && 'error' in result && <Notice tone="error">{errors(result.error)}</Notice>}
      {search && result && 'offers' in result && <Results search={search} offers={result.offers} view={parseView(query)} />}
    </div>
  );
}

async function Results({ search, offers, view }: { search: Search; offers: RoomOffer[]; view: View }) {
  const t = await getTranslations('search');
  const common = await getTranslations('common');
  if (offers.length === 0) return <EmptyState title={t('empty', { city: search.city })} />;

  const results = applyView(offers, view);
  const base = { city: search.city, ...stayQuery(search) };
  const filters = {
    ...base,
    sort: view.sort,
    ...(view.min !== undefined && { min: String(view.min) }),
    ...(view.max !== undefined && { max: String(view.max) }),
  };

  return (
    <div className="flex flex-col gap-8 md:flex-row md:items-start">
      <aside className="md:w-60 md:shrink-0">
        <form className="flex flex-col gap-5" aria-label={t('filters')}>
          {Object.entries(base).map(([name, value]) => (
            <input key={name} type="hidden" name={name} value={value} />
          ))}
          <div className="flex items-center gap-3">
            <h2 className="label-caps font-sans text-xs">{t('filters')}</h2>
            <span aria-hidden="true" className="h-px flex-1 bg-gold" />
          </div>
          <fieldset className="flex flex-col gap-2">
            <legend className="label-caps mb-2 text-muted">{t('priceRange')}</legend>
            <div className="flex gap-3">
              <Field label={t('min')} name="min" type="number" min={0} step="any" defaultValue={view.min} />
              <Field label={t('max')} name="max" type="number" min={0} step="any" defaultValue={view.max} />
            </div>
          </fieldset>
          <label className="flex flex-col gap-2">
            <span className="label-caps text-muted">{t('sort')}</span>
            <select name="sort" defaultValue={view.sort} className="border border-ink bg-paper px-3 py-2.5 text-sm">
              <option value="price_asc">{t('sortPriceAsc')}</option>
              <option value="price_desc">{t('sortPriceDesc')}</option>
              <option value="rating_desc">{t('sortRatingDesc')}</option>
            </select>
          </label>
          <Button type="submit" variant="secondary">
            {t('apply')}
          </Button>
        </form>
      </aside>

      <div className="flex min-w-0 flex-1 flex-col gap-5">
        <div className="flex flex-col gap-1.5">
          <p className="label-caps text-gold-ink">
            {t('summary', {
              nights: common('nights', { count: nightsBetween(search.checkIn, search.checkOut) }),
              guests: common('guests', { count: search.guests }),
            })}
          </p>
          <h1 className="text-3xl md:text-4xl">{t('title', { city: offers[0].city, count: results.total })}</h1>
        </div>
        {results.total === 0 ? (
          <EmptyState
            title={t('emptyFiltered')}
            action={
              <Link href={{ pathname: '/search', query: base }} className={buttonVariants({ variant: 'link' })}>
                {t('clearFilters')}
              </Link>
            }
          />
        ) : (
          results.items.map((offer, index) => (
            <ResultCard key={offer.roomTypeId} offer={offer} stay={search} position={results.start + index + 1} />
          ))
        )}
        <Pagination page={results.page} pageCount={results.pageCount} pathname="/search" query={filters} />
      </div>
    </div>
  );
}
