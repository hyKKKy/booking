'use client';

import { useSearchParams } from 'next/navigation';
import { useLocale, useTranslations } from 'next-intl';
import { Suspense } from 'react';

import { Link, usePathname } from '@/i18n/navigation';
import { routing } from '@/i18n/routing';

const NAMES = { uk: 'UA', en: 'EN' } as const;

function Switcher({ query }: { query: Record<string, string> }) {
  const locale = useLocale();
  const pathname = usePathname();
  const t = useTranslations('common.nav');

  return (
    <nav aria-label={t('language')} className="label-caps flex items-center gap-2">
      {routing.locales.map((option, index) => (
        <span key={option} className="flex items-center gap-2">
          {index > 0 && <span aria-hidden="true" className="text-line">·</span>}
          <Link
            href={{ pathname, query }}
            locale={option}
            lang={option}
            aria-current={option === locale ? 'true' : undefined}
            className={option === locale ? 'py-1 text-ink' : 'py-1 text-muted hover:text-ink'}
          >
            {NAMES[option]}
          </Link>
        </span>
      ))}
    </nav>
  );
}

// Keeps the search (city, dates) when the language changes.
function WithQuery() {
  return <Switcher query={Object.fromEntries(useSearchParams())} />;
}

export function LocaleSwitcher() {
  return (
    <Suspense fallback={<Switcher query={{}} />}>
      <WithQuery />
    </Suspense>
  );
}
