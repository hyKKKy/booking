import { useLocale, useTranslations } from 'next-intl';

import { Button } from '@/components/ui/button';
import { earliestToday, addDays } from '@/lib/dates';
import { cn } from '@/lib/utils';

import { MAX_GUESTS } from './params';

type Props = {
  defaults: { city?: string; checkIn?: string; checkOut?: string; guests?: number };
  /** Where the form is sent; the property page sends it to itself and has no city field. */
  action?: string;
  className?: string;
};

// A plain GET form: the search lives in the URL, works without JavaScript and can be shared.
export function SearchForm({ defaults, action, className }: Props) {
  const t = useTranslations('search.form');
  const locale = useLocale();
  const input = 'w-full min-w-0 border-0 bg-transparent py-1 text-base text-ink';
  const field = 'flex flex-col gap-1 border-b border-line px-5 py-3 md:border-r md:border-b-0';

  return (
    <form
      action={action ?? `/${locale}/search`}
      role="search"
      aria-label={t('label')}
      className={cn('grid w-full border border-ink bg-paper text-left md:flex', className)}
    >
      {action === undefined && (
        <label className={cn(field, 'md:flex-[1.4]')}>
          <span className="label-caps text-muted">{t('city')}</span>
          <input name="city" required minLength={2} maxLength={100} defaultValue={defaults.city} className={input} />
        </label>
      )}
      <label className={cn(field, 'md:flex-1')}>
        <span className="label-caps text-muted">{t('checkIn')}</span>
        <input name="checkIn" type="date" required min={earliestToday()} defaultValue={defaults.checkIn} className={input} />
      </label>
      <label className={cn(field, 'md:flex-1')}>
        <span className="label-caps text-muted">{t('checkOut')}</span>
        <input name="checkOut" type="date" required min={addDays(earliestToday(), 1)} defaultValue={defaults.checkOut} className={input} />
      </label>
      <label className={cn(field, 'md:w-28 md:border-r-0')}>
        <span className="label-caps text-muted">{t('guests')}</span>
        <input name="guests" type="number" required min={1} max={MAX_GUESTS} defaultValue={defaults.guests ?? 2} className={input} />
      </label>
      <Button type="submit" variant="cta">
        {t('submit')}
      </Button>
    </form>
  );
}
