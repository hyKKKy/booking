import type { Locale } from 'next-intl';
import { getFormatter, getTranslations, setRequestLocale } from 'next-intl/server';

import { EmptyState } from '@/components/ui/empty-state';
import { SectionHeading } from '@/components/ui/section-heading';
import { loadManagedHotel } from '@/features/extranet/access';
import { createRoom, createRoomType, updateRoom, updateRoomType } from '@/features/extranet/actions';
import { PartnerForm, type FieldSpec } from '@/features/extranet/partner-form';
import { PropertyShell } from '@/features/extranet/property-shell';
import { getRooms, getRoomTypes, type Room } from '@/lib/api/partner-queries';
import type { RoomType } from '@/lib/api/queries';
import { signedInRead } from '@/lib/auth/session';
import { moneyFormat } from '@/lib/money';

export default async function RoomsPage({ params }: { params: Promise<{ locale: Locale; id: string }> }) {
  const { locale, id } = await params;
  setRequestLocale(locale);
  const path = `/extranet/properties/${id}/rooms`;
  const { hotel } = await loadManagedHotel(locale, id, path);
  const [roomTypes, rooms] = await signedInRead(Promise.all([getRoomTypes(id), getRooms(id)]), locale, path);
  const t = await getTranslations('extranet');
  const common = await getTranslations('common');
  const format = await getFormatter();

  const typeFields = (type?: RoomType): FieldSpec[] => [
    { name: 'name', label: t('fields.name'), value: type?.name, maxLength: 50 },
    { name: 'capacity', label: t('fields.capacity'), value: type && String(type.capacity), inputMode: 'numeric' },
    { name: 'basePrice', label: t('fields.basePrice'), value: type && String(type.basePrice), inputMode: 'decimal' },
    { name: 'description', label: t('fields.description'), value: type?.description ?? '', maxLength: 200, optional: true, wide: true },
  ];
  const roomFields = (typeId: string, room?: Room): FieldSpec[] => [
    { name: 'number', label: t('fields.roomNumber'), value: room?.number, maxLength: 6 },
    {
      name: 'roomTypeId',
      label: t('fields.roomType'),
      type: 'select',
      value: typeId,
      options: roomTypes.map((type) => ({ value: type.id, label: type.name })),
    },
  ];
  const summary = 'label-caps cursor-pointer py-1';

  return (
    <PropertyShell hotel={hotel} tab="rooms">
      <SectionHeading>{t('rooms.types')}</SectionHeading>
      {roomTypes.length === 0 && <EmptyState title={t('rooms.noTypes')} />}

      {roomTypes.map((type) => {
        const own = rooms.filter((room) => room.roomTypeId === type.id);
        return (
          <section key={type.id} aria-label={type.name} className="flex flex-col gap-4 border border-ink p-4 sm:p-5">
            <div className="flex flex-col gap-1">
              <h3 className="text-xl break-words">{type.name}</h3>
              <p className="text-sm text-muted">
                {t('rooms.summary', {
                  guests: common('guests', { count: type.capacity }),
                  price: format.number(type.basePrice, moneyFormat),
                })}
              </p>
            </div>
            <details className="border-t border-line pt-3">
              <summary className={summary}>{t('rooms.editType')}</summary>
              <div className="pt-3">
                <PartnerForm action={updateRoomType} hidden={{ id: type.id }} fields={typeFields(type)} submitLabel={t('save')} variant="secondary" />
              </div>
            </details>
            <div className="flex flex-col gap-2 border-t border-line pt-3">
              <p className="label-caps text-muted">{t('rooms.rooms')}</p>
              {own.length === 0 && <p className="text-sm text-warning">{t('rooms.noRooms')}</p>}
              <ul className="flex flex-wrap items-start gap-2">
                {own.map((room) => (
                  <li key={room.id}>
                    <details className="border border-line px-3 py-1.5">
                      <summary className="cursor-pointer text-sm">{t('rooms.editRoom', { number: room.number })}</summary>
                      <div className="py-3">
                        <PartnerForm action={updateRoom} hidden={{ id: room.id }} fields={roomFields(type.id, room)} submitLabel={t('save')} variant="secondary" />
                      </div>
                    </details>
                  </li>
                ))}
              </ul>
              <details className="pt-1">
                <summary className={summary}>{t('rooms.newRoom')}</summary>
                <div className="pt-3">
                  <PartnerForm action={createRoom} fields={roomFields(type.id)} submitLabel={t('create')} variant="secondary" />
                </div>
              </details>
            </div>
          </section>
        );
      })}

      <section aria-label={t('rooms.newType')} className="flex flex-col gap-4 border border-t-4 border-ink border-t-gold p-4 sm:p-5">
        <h3 className="text-xl">{t('rooms.newType')}</h3>
        <PartnerForm action={createRoomType} hidden={{ hotelId: hotel.id }} fields={typeFields()} submitLabel={t('create')} />
      </section>
    </PropertyShell>
  );
}
