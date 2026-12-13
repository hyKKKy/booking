import type { Metadata } from 'next';
import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { SectionHeading } from '@/components/ui/section-heading';
import { createHotel } from '@/features/extranet/actions';
import { hotelFields } from '@/features/extranet/hotel-fields';
import { PartnerForm } from '@/features/extranet/partner-form';
import { requireSession } from '@/lib/auth/session';

type Props = { params: Promise<{ locale: Locale }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'extranet' });
  return { title: t('add') };
}

export default async function NewHotelPage({ params }: Props) {
  const { locale } = await params;
  setRequestLocale(locale);
  await requireSession(locale, '/extranet/properties/new');
  const t = await getTranslations('extranet');

  return (
    <div className="mx-auto flex max-w-2xl flex-col gap-5 px-4 py-8 sm:px-6">
      <SectionHeading>{t('add')}</SectionHeading>
      <p className="text-sm text-muted">{t('newNote')}</p>
      <PartnerForm action={createHotel} fields={hotelFields((key) => t(`fields.${key}`))} submitLabel={t('create')} />
    </div>
  );
}
