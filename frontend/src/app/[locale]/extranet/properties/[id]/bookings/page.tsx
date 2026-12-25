import type { Locale } from 'next-intl';
import { getFormatter, getTranslations, setRequestLocale } from 'next-intl/server';

import { Button } from '@/components/ui/button';
import { EmptyState } from '@/components/ui/empty-state';
import { Pagination } from '@/components/ui/pagination';
import { loadManagedHotel } from '@/features/extranet/access';
import { cancelHotelBooking, checkIn, checkOut, confirmBooking } from '@/features/extranet/actions';
import { PartnerForm } from '@/features/extranet/partner-form';
import { PropertyShell } from '@/features/extranet/property-shell';
import { staffActions } from '@/features/extranet/rules';
import { first, type SearchParams } from '@/features/search/params';
import { redirect } from '@/i18n/navigation';
import { getHotelBookings, getRooms, getRoomTypes } from '@/lib/api/partner-queries';
import type { BookingStatus } from '@/lib/api/queries';
import { signedInRead } from '@/lib/auth/session';
import { toUtcDate } from '@/lib/dates';
import { moneyFormat } from '@/lib/money';
import { pageAfterEnd, parsePage } from '@/lib/page';

const PAGE_SIZE = 20;
const STATUSES: BookingStatus[] = ['Pending', 'Confirmed', 'CheckedIn', 'CheckedOut', 'Cancelled', 'Expired'];

type Props = { params: Promise<{ locale: Locale; id: string }>; searchParams: Promise<SearchParams> };

export default async function HotelBookingsPage({ params, searchParams }: Props) {
  const { locale, id } = await params;
  setRequestLocale(locale);
  const path = `/extranet/properties/${id}/bookings`;
  const { hotel, user } = await loadManagedHotel(locale, id, path);
  const query = await searchParams;
  const status = STATUSES.find((item) => item === first(query.status));
  const page = parsePage(first(query.page));
  const [{ items, totalCount }, roomTypes, rooms] = await signedInRead(
    Promise.all([getHotelBookings(id, status, page, PAGE_SIZE), getRoomTypes(id), getRooms(id)]),
    locale,
    path,
  );
  const last = pageAfterEnd(page, totalCount, PAGE_SIZE);
  if (last) redirect({ href: { pathname: path, query: status ? { status, page: last } : { page: last } }, locale });
  const t = await getTranslations('extranet.bookings');
  const statuses = await getTranslations('account.status');
  const format = await getFormatter();
  const day = (date: string) => format.dateTime(toUtcDate(date), { day: 'numeric', month: 'short', year: 'numeric' });

  return (
    <PropertyShell hotel={hotel} tab="bookings">
      <form className="flex flex-wrap items-end gap-3">
        <label className="flex flex-col gap-1.5">
          <span className="label-caps text-muted">{t('filter')}</span>
          <select key={status ?? ''} name="status" defaultValue={status ?? ''} className="border border-ink bg-paper px-3 py-2.5 text-sm">
            <option value="">{t('all')}</option>
            {STATUSES.map((item) => (
              <option key={item} value={item}>
                {statuses(item)}
              </option>
            ))}
          </select>
        </label>
        <Button type="submit" variant="secondary">
          {t('apply')}
        </Button>
      </form>

      {items.length === 0 ? (
        <EmptyState title={t('empty')} />
      ) : (
        <ul className="flex flex-col border border-ink">
          {items.map((booking) => {
            const actions = staffActions(booking, user.isAdmin, new Date(), hotel.timeZoneId);
            const ofType = rooms.filter((room) => room.roomTypeId === booking.roomTypeId);
            const assigned = rooms.find((room) => room.id === booking.roomId);
            const hidden = { bookingId: booking.id };
            // Tells apart the equal buttons of different bookings for a screen reader.
            const context = `${booking.guestName ?? t('guestHidden')}, ${day(booking.checkIn)}`;

            return (
              <li key={booking.id} className="grid gap-4 border-b border-line p-4 last:border-b-0 lg:grid-cols-[1.4fr_1fr_1fr]">
                <div className="flex min-w-0 flex-col gap-1">
                  <p className="label-caps text-gold-ink">{statuses(booking.status)}</p>
                  <p className="font-semibold break-words">{booking.guestName ?? <span className="text-muted">{t('guestHidden')}</span>}</p>
                  {booking.guestEmail && <p className="text-sm break-all text-muted">{booking.guestEmail}</p>}
                </div>
                <div className="flex flex-col gap-1 text-sm">
                  <p>
                    {day(booking.checkIn)} — {day(booking.checkOut)}
                  </p>
                  <p className="break-words text-muted">
                    {roomTypes.find((type) => type.id === booking.roomTypeId)?.name}
                    {assigned && ` · ${t('room', { number: assigned.number })}`}
                  </p>
                  <p className="font-display text-xl">{format.number(booking.totalPrice, moneyFormat)}</p>
                </div>
                <div className="flex flex-col items-start gap-3">
                  {actions.includes('confirm') && <PartnerForm action={confirmBooking} hidden={hidden} submitLabel={t('confirm')} context={context} />}
                  {actions.includes('check-in') &&
                    (ofType.length === 0 ? (
                      <p className="text-sm text-warning">{t('noRoomsOfType')}</p>
                    ) : (
                      <PartnerForm
                        action={checkIn}
                        hidden={hidden}
                        fields={[
                          {
                            name: 'roomId',
                            label: t('chooseRoom'),
                            type: 'select',
                            value: ofType[0].id,
                            options: ofType.map((room) => ({ value: room.id, label: room.number })),
                          },
                        ]}
                        submitLabel={t('checkIn')}
                        context={context}
                      />
                    ))}
                  {actions.includes('check-out') && <PartnerForm action={checkOut} hidden={hidden} submitLabel={t('checkOut')} context={context} />}
                  {actions.includes('cancel') && (
                    <details>
                      <summary className="label-caps cursor-pointer py-1">{t('cancel')}</summary>
                      <div className="flex flex-col gap-2 pt-2">
                        <p className="text-sm">{t('cancelNote')}</p>
                        <PartnerForm action={cancelHotelBooking} hidden={hidden} submitLabel={t('cancelConfirm')} variant="secondary" />
                      </div>
                    </details>
                  )}
                </div>
              </li>
            );
          })}
        </ul>
      )}
      <Pagination page={page} pageCount={Math.ceil(totalCount / PAGE_SIZE)} pathname={path} query={status ? { status } : {}} />
    </PropertyShell>
  );
}
