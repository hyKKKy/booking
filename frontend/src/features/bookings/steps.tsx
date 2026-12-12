import { useTranslations } from 'next-intl';

import { cn } from '@/lib/utils';

const STEPS = [
  { numeral: 'I', key: 'stepRoom' },
  { numeral: 'II', key: 'stepReview' },
  { numeral: 'III', key: 'stepPayment' },
] as const;

export function Steps({ current }: { current: 2 | 3 }) {
  const t = useTranslations('checkout');

  return (
    <ol aria-label={t('steps')} className="flex flex-wrap items-center gap-3">
      {STEPS.map(({ numeral, key }, index) => (
        <li key={key} aria-current={index + 1 === current ? 'step' : undefined} className="flex items-center gap-3">
          {index > 0 && <span aria-hidden="true" className="h-px w-8 bg-line" />}
          <span className={cn('font-display text-lg', index + 1 === current ? 'text-gold-ink' : 'text-muted')}>{numeral}</span>
          <span className={cn('label-caps', index + 1 === current ? 'text-ink' : 'text-muted')}>{t(key)}</span>
        </li>
      ))}
    </ol>
  );
}
