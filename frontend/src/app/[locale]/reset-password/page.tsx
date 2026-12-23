import type { Metadata } from 'next';
import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { SectionHeading } from '@/components/ui/section-heading';
import { ResetPasswordForm } from '@/features/auth/password-forms';

type Props = { params: Promise<{ locale: Locale }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'auth.reset' });
  return { title: t('title'), robots: { index: false } };
}

export default async function ResetPasswordPage({ params }: Props) {
  setRequestLocale((await params).locale);
  const t = await getTranslations('auth.reset');

  return (
    <div className="mx-auto flex max-w-md flex-col gap-5 px-4 py-14">
      <SectionHeading>{t('title')}</SectionHeading>
      <ResetPasswordForm />
    </div>
  );
}
