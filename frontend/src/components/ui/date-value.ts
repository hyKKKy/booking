'use client';

import { useFormatter, useTranslations } from 'next-intl';

import { toUtcDate } from '@/lib/dates';

/** What a date trigger shows: the month as a word, so that nobody has to guess the order of day and month. */
export function useDateValue() {
  const format = useFormatter();
  const t = useTranslations('common.datePicker');

  return (date: string) =>
    date ? format.dateTime(toUtcDate(date), { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' }) : t('placeholder');
}
