'use client';

import { useTranslations } from 'next-intl';
import { useId, useState, type FormEvent } from 'react';

import { Calendar } from '@/components/ui/calendar';
import { CalendarDialog } from '@/components/ui/calendar-dialog';
import { useDateValue } from '@/components/ui/date-value';
import { addDays, earliestToday, fromCalendarDate, toCalendarDate } from '@/lib/dates';
import { useHydrated } from '@/lib/use-hydrated';

import { pickStayDate, type StayDraft, type StayEnd } from './stay-selection';

const ENDS: StayEnd[] = ['checkIn', 'checkOut'];

type Props = { defaults: Partial<StayDraft>; fieldClassName: string };

/** Check-in and check-out of the search form: two triggers that share one calendar. */
export function StayDates({ defaults, fieldClassName }: Props) {
  const t = useTranslations('search.form');
  const show = useDateValue();
  const hydrated = useHydrated();
  const id = useId();
  const first = earliestToday();
  const min: StayDraft = { checkIn: first, checkOut: addDays(first, 1) };
  // A date from an old link that has passed is dropped, so that the form asks for it again.
  const usable = (end: StayEnd) => {
    const date = defaults[end];
    return date && date >= min[end] ? date : '';
  };
  const [stay, setStay] = useState<StayDraft>(() => ({ checkIn: usable('checkIn'), checkOut: usable('checkOut') }));
  const [choosing, setChoosing] = useState<StayEnd | null>(null);

  // The browser's own message would be in its language, not the site's: open the calendar instead, but
  // only when this is the first field of the form still to fill in.
  const onInvalid = (end: StayEnd) => (event: FormEvent<HTMLInputElement>) => {
    event.preventDefault();
    if (event.currentTarget.form?.querySelector(':invalid') === event.currentTarget) setChoosing(end);
  };

  if (!hydrated) {
    return ENDS.map((end) => (
      <label key={end} className={fieldClassName}>
        <span className="label-caps text-muted">{t(end)}</span>
        <input
          name={end}
          type="date"
          required
          min={min[end]}
          defaultValue={defaults[end]}
          className="w-full min-w-0 border-0 bg-transparent py-1 text-base text-ink"
        />
      </label>
    ));
  }

  const from = stay.checkIn ? toCalendarDate(stay.checkIn) : undefined;
  const to = stay.checkOut ? toCalendarDate(stay.checkOut) : undefined;

  return (
    <>
      {ENDS.map((end) => (
        <div key={end} className={`relative ${fieldClassName}`}>
          <span id={`${id}-${end}-label`} className="label-caps text-muted">
            {t(end)}
          </span>
          <button
            type="button"
            id={`${id}-${end}`}
            aria-haspopup="dialog"
            aria-labelledby={`${id}-${end}-label ${id}-${end}`}
            onClick={() => setChoosing(end)}
            className="cursor-pointer py-1 text-left text-base whitespace-nowrap text-ink after:absolute after:inset-0"
          >
            {show(stay[end])}
          </button>
          {/* Takes part in the form's validation and sends the value; a hidden input would not be validated. */}
          <input
            name={end}
            value={stay[end]}
            onChange={() => {}}
            onInvalid={onInvalid(end)}
            required
            tabIndex={-1}
            aria-hidden
            className="pointer-events-none absolute bottom-0 left-5 h-px w-px opacity-0"
          />
        </div>
      ))}
      <CalendarDialog open={choosing !== null} title={t(choosing ?? 'checkIn')} onClose={() => setChoosing(null)}>
        <Calendar
          mode="range"
          autoFocus
          selected={{ from, to }}
          defaultMonth={from ?? toCalendarDate(first)}
          disabled={{ before: toCalendarDate(first) }}
          onSelect={(_, day) => {
            const picked = pickStayDate(stay, choosing ?? 'checkIn', fromCalendarDate(day));
            setStay(picked.stay);
            setChoosing(picked.next);
          }}
        />
      </CalendarDialog>
    </>
  );
}
