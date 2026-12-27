'use client';

import { useId, useState } from 'react';

import { Calendar } from '@/components/ui/calendar';
import { CalendarDialog } from '@/components/ui/calendar-dialog';
import { useDateValue } from '@/components/ui/date-value';
import { Field } from '@/components/ui/field';
import { fromCalendarDate, toCalendarDate } from '@/lib/dates';
import { useHydrated } from '@/lib/use-hydrated';
import { cn } from '@/lib/utils';

type Props = {
  label: string;
  name: string;
  defaultValue?: string;
  min?: string;
  max?: string;
  required?: boolean;
  hint?: string;
  error?: string;
  /** A new value here brings the field back to its default, as a form reset does for native inputs. */
  resetKey?: unknown;
  className?: string;
};

/** One calendar date, sent with the form as yyyy-mm-dd. Without JavaScript it is a native date input. */
export function DateField({ label, name, defaultValue = '', min, max, required, hint, error, resetKey, className }: Props) {
  const hydrated = useHydrated();
  const show = useDateValue();
  const id = useId();
  const [open, setOpen] = useState(false);
  const [value, setValue] = useState(defaultValue);
  const [seenKey, setSeenKey] = useState(resetKey);
  if (seenKey !== resetKey) {
    setSeenKey(resetKey);
    setValue(defaultValue);
  }

  if (!hydrated) {
    const props = { label, name, defaultValue, min, max, required, hint, error, className };
    return <Field type="date" {...props} />;
  }

  const description = error ?? hint;
  const selected = value ? toCalendarDate(value) : undefined;
  const bounds = [...(min ? [{ before: toCalendarDate(min) }] : []), ...(max ? [{ after: toCalendarDate(max) }] : [])];

  return (
    <div className={cn('flex flex-col gap-1.5', className)}>
      <span id={`${id}-label`} className="label-caps text-muted">
        {label}
      </span>
      <button
        type="button"
        id={id}
        aria-haspopup="dialog"
        aria-labelledby={`${id}-label ${id}`}
        aria-describedby={description ? `${id}-description` : undefined}
        onClick={() => setOpen(true)}
        className={cn('cursor-pointer border-b py-2.5 text-left text-base', error ? 'border-danger' : 'border-ink')}
      >
        {show(value)}
      </button>
      <input type="hidden" name={name} value={value} />
      {description && (
        <p id={`${id}-description`} className={cn('text-[13px]', error ? 'text-danger' : 'text-muted')}>
          {description}
        </p>
      )}
      <CalendarDialog open={open} title={label} onClose={() => setOpen(false)}>
        <Calendar
          mode="single"
          autoFocus
          selected={selected}
          defaultMonth={selected ?? (min ? toCalendarDate(min) : undefined)}
          disabled={bounds}
          onSelect={(_, day) => {
            setValue(fromCalendarDate(day));
            setOpen(false);
          }}
        />
      </CalendarDialog>
    </div>
  );
}
