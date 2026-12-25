import type { Metadata } from 'next';
import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { SectionHeading } from '@/components/ui/section-heading';
import { ChangePasswordForm } from '@/features/auth/password-forms';
import { requireSession } from '@/lib/auth/session';

type Props = { params: Promise<{ locale: Locale }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'auth.change' });
  return { title: t('title'), robots: { index: false } };
}

export default async function ChangePasswordPage({ params }: Props) {
  const { locale } = await params;
  setRequestLocale(locale);
  await requireSession(locale, '/account/password');
  const t = await getTranslations('auth.change');

  return (
    <div className="mx-auto flex max-w-md flex-col gap-5 px-4 py-14">
      <SectionHeading>{t('title')}</SectionHeading>
      <ChangePasswordForm />
    </div>
  );
}
