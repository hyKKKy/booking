import { useTranslations } from 'next-intl';

import { Link } from '@/i18n/navigation';
import { cn } from '@/lib/utils';

type Props = { page: number; pageCount: number; pathname: string; query?: Record<string, string> };

export function Pagination({ page, pageCount, pathname, query = {} }: Props) {
  const t = useTranslations('common.pagination');
  if (pageCount <= 1) return null;

  const to = (target: number) => ({ pathname, query: { ...query, page: String(target) } });
  const item = 'label-caps inline-flex min-h-9 min-w-9 items-center justify-center px-3';

  return (
    <nav aria-label={t('label')} className="flex flex-wrap items-center justify-center gap-1.5 pt-3">
      {page > 1 && (
        <Link href={to(page - 1)} className={cn(item, 'underline decoration-gold underline-offset-4')}>
          {t('previous')}
        </Link>
      )}
      {Array.from({ length: pageCount }, (_, index) => index + 1).map((number) => (
        <Link
          key={number}
          href={to(number)}
          aria-current={number === page ? 'page' : undefined}
          className={cn(item, number === page ? 'bg-ink text-gold-light' : 'border border-line')}
        >
          {number}
        </Link>
      ))}
      {page < pageCount && (
        <Link href={to(page + 1)} className={cn(item, 'underline decoration-gold underline-offset-4')}>
          {t('next')}
        </Link>
      )}
    </nav>
  );
}
