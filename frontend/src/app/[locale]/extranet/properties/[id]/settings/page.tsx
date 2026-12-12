import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { loadManagedHotel } from '@/features/extranet/access';
import { updateHotel } from '@/features/extranet/actions';
import { hotelFields } from '@/features/extranet/hotel-fields';
import { PartnerForm } from '@/features/extranet/partner-form';
import { PropertyShell } from '@/features/extranet/property-shell';

export default async function SettingsPage({ params }: { params: Promise<{ locale: Locale; id: string }> }) {
  const { locale, id } = await params;
  setRequestLocale(locale);
  const { hotel } = await loadManagedHotel(locale, id, `/extranet/properties/${id}/settings`);
  const t = await getTranslations('extranet');

  return (
    <PropertyShell hotel={hotel} tab="settings">
      <div className="flex max-w-2xl flex-col gap-4">
        <p className="text-sm text-muted">{t('reviewNote')}</p>
        <PartnerForm
          action={updateHotel}
          hidden={{ id: hotel.id }}
          fields={hotelFields((key) => t(`fields.${key}`), hotel)}
          submitLabel={t('save')}
        />
      </div>
    </PropertyShell>
  );
}
