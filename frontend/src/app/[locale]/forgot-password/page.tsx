import type { Metadata } from 'next';
import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { SectionHeading } from '@/components/ui/section-heading';
import { ForgotPasswordForm } from '@/features/auth/password-forms';

type Props = { params: Promise<{ locale: Locale }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'auth.forgot' });
  return { title: t('title'), robots: { index: false } };
}

export default async function ForgotPasswordPage({ params }: Props) {
  setRequestLocale((await params).locale);
  const t = await getTranslations('auth.forgot');

  return (
    <div className="mx-auto flex max-w-md flex-col gap-5 px-4 py-14">
      <SectionHeading>{t('title')}</SectionHeading>
      <ForgotPasswordForm />
    </div>
  );
}
