import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { buttonVariants } from '@/components/ui/button';
import { Diamond } from '@/components/ui/diamond';
import { SectionHeading } from '@/components/ui/section-heading';
import { defaultStay, stayQuery } from '@/features/search/params';
import { SearchForm } from '@/features/search/search-form';
import { Link } from '@/i18n/navigation';
import { routing } from '@/i18n/routing';

const CITIES = [
  { key: 'odesa', numeral: 'I', tone: 'bg-ink' },
  { key: 'lviv', numeral: 'II', tone: 'bg-primary' },
  { key: 'kyiv', numeral: 'III', tone: 'bg-ink' },
  { key: 'frankivsk', numeral: 'IV', tone: 'bg-primary' },
] as const;

const VALUES = ['price', 'cancel', 'hold'] as const;

export default async function HomePage({ params }: { params: Promise<{ locale: Locale }> }) {
  setRequestLocale((await params).locale);
  const t = await getTranslations('home');
  // A hotel's city is one free text, so both languages search the same spelling of it.
  const stored = await getTranslations({ locale: routing.defaultLocale, namespace: 'home' });
  const stay = defaultStay();

  return (
    <>
      <section className="bg-ink text-paper">
        <div className="mx-auto flex max-w-6xl flex-col items-center gap-5 px-4 py-16 text-center sm:px-6 md:py-20">
          <div aria-hidden="true" className="flex w-64 items-center gap-3">
            <span className="h-px flex-1 bg-gold" />
            <Diamond size={12} />
            <span className="h-px flex-1 bg-gold" />
          </div>
          <p className="label-caps text-gold-light">{t('kicker')}</p>
          <h1 className="text-4xl md:text-6xl">{t('title')}</h1>
          <p className="max-w-xl text-lg text-line">{t('subtitle')}</p>
          <SearchForm defaults={{ guests: stay.guests }} className="mt-4 max-w-4xl border-gold" />
        </div>
      </section>

      <section className="mx-auto flex max-w-6xl flex-col gap-7 px-4 py-16 sm:px-6">
        <SectionHeading>{t('destinations')}</SectionHeading>
        <ul className="grid gap-5 sm:grid-cols-2 lg:grid-cols-4">
          {CITIES.map(({ key, numeral, tone }) => (
            <li key={key}>
              <Link
                href={{ pathname: '/search', query: { city: stored(`city.${key}`), ...stayQuery(stay) } }}
                className={`group flex min-h-48 flex-col justify-between p-6 text-paper ${tone}`}
              >
                <span className="label-caps text-gold-light">{numeral}</span>
                <span className="flex flex-col gap-2">
                  <span className="font-display text-3xl">{t(`city.${key}`)}</span>
                  <span className="h-0.5 w-10 bg-gold transition-all duration-300 group-hover:w-full group-focus-visible:w-full" />
                  <span className="text-[13px] text-line">{t(`cityNote.${key}`)}</span>
                </span>
              </Link>
            </li>
          ))}
        </ul>
      </section>

      <section className="mx-auto grid max-w-6xl gap-8 border-t border-line px-4 py-14 sm:px-6 md:grid-cols-3">
        {VALUES.map((key) => (
          <div key={key} className="flex flex-col gap-2.5 md:border-l md:border-line md:pl-7 md:first:border-l-0 md:first:pl-0">
            <Diamond size={14} />
            <h2 className="label-caps font-sans text-[13px]">{t(`values.${key}.title`)}</h2>
            <p className="text-[15px] text-muted">{t(`values.${key}.text`)}</p>
          </div>
        ))}
      </section>

      <section className="border-y border-gold bg-gold-soft">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-6 px-4 py-12 sm:px-6">
          <div className="flex max-w-xl flex-col gap-2">
            <p className="label-caps">{t('partner.kicker')}</p>
            <h2 className="text-3xl">{t('partner.title')}</h2>
            <p>{t('partner.text')}</p>
          </div>
          <Link href="/extranet/properties/new" className={buttonVariants({ variant: 'primary' })}>
            {t('partner.action')}
          </Link>
        </div>
      </section>
    </>
  );
}
