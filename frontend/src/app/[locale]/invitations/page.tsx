import type { Metadata } from 'next';
import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { SectionHeading } from '@/components/ui/section-heading';
import { Invitation } from '@/features/extranet/invitation';
import { isSignedIn } from '@/lib/auth/session';

type Props = { params: Promise<{ locale: Locale }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'extranet.invitation' });
  return { title: t('title'), robots: { index: false } };
}

export default async function InvitationPage({ params }: Props) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations('extranet.invitation');

  return (
    <div className="mx-auto flex max-w-xl flex-col gap-5 px-4 py-10 sm:px-6">
      <SectionHeading>{t('title')}</SectionHeading>
      <Invitation signedIn={await isSignedIn()} />
    </div>
  );
}
