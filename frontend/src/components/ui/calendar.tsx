'use client';

import { useLocale } from 'next-intl';
import { DayPicker, type DayPickerProps } from 'react-day-picker';
import { enGB, uk } from 'react-day-picker/locale';

const day = 'size-10 p-0 text-center text-sm';
const navButton = 'inline-flex size-10 cursor-pointer items-center justify-center border border-line aria-disabled:cursor-not-allowed aria-disabled:opacity-40';

const classNames: DayPickerProps['classNames'] = {
  months: 'relative',
  month: 'flex flex-col gap-3',
  month_caption: 'flex h-10 items-center justify-center font-display text-lg capitalize',
  nav: 'absolute inset-x-0 top-0 flex justify-between',
  button_previous: navButton,
  button_next: navButton,
  chevron: 'size-4 fill-ink',
  month_grid: 'border-collapse',
  weekday: 'label-caps size-10 text-muted',
  day,
  day_button: 'size-full cursor-pointer hover:bg-gold-soft disabled:cursor-not-allowed disabled:hover:bg-transparent',
  today: 'font-bold underline decoration-gold decoration-2 underline-offset-4',
  selected: 'bg-ink text-gold-light [&>button]:hover:bg-gold [&>button]:hover:text-ink',
  range_middle: 'bg-gold-wash! text-ink!',
  disabled: 'text-muted opacity-40',
  outside: 'text-muted',
  hidden: 'invisible',
};

/** The month grid in the site's language, whatever language the browser is set to. */
export function Calendar(props: DayPickerProps) {
  const locale = useLocale();

  return <DayPicker locale={locale === 'uk' ? uk : enGB} classNames={classNames} {...props} />;
}
