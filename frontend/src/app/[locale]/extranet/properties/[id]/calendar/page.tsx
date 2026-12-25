import type { Locale } from 'next-intl';
import { getFormatter, getTranslations, setRequestLocale } from 'next-intl/server';

import { Button, buttonVariants } from '@/components/ui/button';
import { EmptyState } from '@/components/ui/empty-state';
import { loadManagedHotel } from '@/features/extranet/access';
import { resetPrices, setPrices } from '@/features/extranet/actions';
import { MAX_DAYS_AHEAD, monthBounds, monthGrid, parseMonth, shiftMonth } from '@/features/extranet/calendar';
import { PartnerForm, type FieldSpec } from '@/features/extranet/partner-form';
import { PropertyShell } from '@/features/extranet/property-shell';
import { first, type SearchParams } from '@/features/search/params';
import { Link } from '@/i18n/navigation';
import { getPriceOverrides, getRoomTypes } from '@/lib/api/partner-queries';
import { signedInRead } from '@/lib/auth/session';
import { addDays, toUtcDate, today } from '@/lib/dates';
import { moneyFormat } from '@/lib/money';
import { cn } from '@/lib/utils';

type Props = { params: Promise<{ locale: Locale; id: string }>; searchParams: Promise<SearchParams> };

export default async function CalendarPage({ params, searchParams }: Props) {
  const { locale, id } = await params;
  setRequestLocale(locale);
  const path = `/extranet/properties/${id}/calendar`;
  const { hotel } = await loadManagedHotel(locale, id, path);
  const query = await searchParams;
  const roomTypes = await signedInRead(getRoomTypes(id), locale, path);
  const type = roomTypes.find((item) => item.id === first(query.type)) ?? roomTypes[0];
  const t = await getTranslations('extranet');
  const format = await getFormatter();

  if (!type) {
    return (
      <PropertyShell hotel={hotel} tab="calendar">
        <EmptyState
          title={t('calendar.needType')}
          action={
            <Link href={`/extranet/properties/${id}/rooms`} className={buttonVariants({ variant: 'link' })}>
              {t('tabs.rooms')}
            </Link>
          }
        />
      </PropertyShell>
    );
  }

  const month = parseMonth(first(query.month), new Date(), hotel.timeZoneId);
  const bounds = monthBounds(new Date(), hotel.timeZoneId);
  const grid = monthGrid(month);
  const prices = await signedInRead(getPriceOverrides(type.id, grid.from, grid.to), locale, path);
  const now = today(new Date(), hotel.timeZoneId);
  // 2024-01-01 was a Monday.
  const weekdays = Array.from({ length: 7 }, (_, index) =>
    format.dateTime(toUtcDate(addDays('2024-01-01', index)), { weekday: 'short' }),
  );
  const toMonth = (value: string) => ({ pathname: path, query: { type: type.id, month: value } });
  const furthest = addDays(now, MAX_DAYS_AHEAD - 1);
  const rangeFields: FieldSpec[] = [
    { name: 'from', label: t('fields.firstNight'), type: 'date', min: now, max: furthest },
    { name: 'lastNight', label: t('fields.lastNight'), type: 'date', min: now, max: furthest },
  ];
  const arrow = 'label-caps inline-flex min-h-9 min-w-9 items-center justify-center border border-line';

  return (
    <PropertyShell hotel={hotel} tab="calendar">
      <form className="flex flex-wrap items-end gap-3">
        <input type="hidden" name="month" value={month} />
        <label className="flex flex-col gap-1.5">
          <span className="label-caps text-muted">{t('fields.roomType')}</span>
          <select key={type.id} name="type" defaultValue={type.id} className="border border-ink bg-paper px-3 py-2.5 text-sm">
            {roomTypes.map((item) => (
              <option key={item.id} value={item.id}>
                {item.name}
              </option>
            ))}
          </select>
        </label>
        <Button type="submit" variant="secondary">
          {t('calendar.show')}
        </Button>
      </form>

      <p className="text-sm text-muted">{t('calendar.base', { price: format.number(type.basePrice, moneyFormat) })}</p>

      <div className="flex flex-col gap-3">
        <div className="flex items-center justify-between gap-3">
          {month > bounds.first ? (
            <Link href={toMonth(shiftMonth(month, -1))} aria-label={t('calendar.previous')} className={arrow}>
              ←
            </Link>
          ) : (
            <span className="w-9" />
          )}
          <h2 className="text-2xl first-letter:uppercase">
            {format.dateTime(toUtcDate(grid.from), { month: 'long', year: 'numeric' })}
          </h2>
          {month < bounds.last ? (
            <Link href={toMonth(shiftMonth(month, 1))} aria-label={t('calendar.next')} className={arrow}>
              →
            </Link>
          ) : (
            <span className="w-9" />
          )}
        </div>

        <div aria-hidden="true" className="label-caps grid grid-cols-7 text-center text-muted">
          {weekdays.map((day) => (
            <span key={day} className="py-1">
              {day}
            </span>
          ))}
        </div>
        <ol className="grid grid-cols-7 border-t border-l border-line">
          {Array.from({ length: grid.leading }, (_, index) => (
            <li key={index} aria-hidden="true" className="border-r border-b border-line" />
          ))}
          {grid.days.map((day) => {
            const custom = prices.get(day);
            return (
              <li
                key={day}
                data-date={day}
                className={cn(
                  'flex min-h-16 min-w-0 flex-col justify-between gap-1 border-r border-b border-line p-0.5 sm:p-2',
                  custom !== undefined && 'bg-gold-wash',
                  day < now && 'bg-mist text-muted',
                )}
              >
                <span className="text-xs">
                  <span aria-hidden="true">{Number(day.slice(8))}</span>
                  <span className="sr-only">{format.dateTime(toUtcDate(day), { day: 'numeric', month: 'long' })}</span>
                </span>
                <span className={cn('text-right font-display text-[10px] wrap-anywhere sm:text-base', custom === undefined && 'text-muted')}>
                  {format.number(custom ?? type.basePrice, { maximumFractionDigits: 2 })}
                  {custom !== undefined && <span className="sr-only"> {t('calendar.custom')}</span>}
                </span>
              </li>
            );
          })}
        </ol>
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <section aria-label={t('calendar.set')} className="flex flex-col gap-4 border border-t-4 border-ink border-t-gold p-5">
          <h3 className="text-xl">{t('calendar.set')}</h3>
          <PartnerForm
            key={type.id}
            action={setPrices}
            hidden={{ roomTypeId: type.id }}
            fields={[...rangeFields, { name: 'price', label: t('fields.price'), inputMode: 'decimal' }]}
            submitLabel={t('calendar.setSubmit')}
          />
        </section>
        <section aria-label={t('calendar.reset')} className="flex flex-col gap-4 border border-line p-5">
          <h3 className="text-xl">{t('calendar.reset')}</h3>
          <PartnerForm
            key={type.id}
            action={resetPrices}
            hidden={{ roomTypeId: type.id }}
            fields={rangeFields}
            submitLabel={t('calendar.resetSubmit')}
            variant="secondary"
          />
        </section>
      </div>
    </PropertyShell>
  );
}
