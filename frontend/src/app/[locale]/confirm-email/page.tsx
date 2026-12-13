import type { Metadata } from 'next';
import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { SectionHeading } from '@/components/ui/section-heading';
import { ConfirmEmail } from '@/features/auth/confirm-email';
import { isSignedIn } from '@/lib/auth/session';

type Props = { params: Promise<{ locale: Locale }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'auth.confirm' });
  return { title: t('title'), robots: { index: false } };
}

export default async function ConfirmEmailPage({ params }: Props) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations('auth.confirm');

  return (
    <div className="mx-auto flex max-w-xl flex-col gap-5 px-4 py-10 sm:px-6">
      <SectionHeading>{t('title')}</SectionHeading>
      <ConfirmEmail signedIn={await isSignedIn()} />
    </div>
  );
}
