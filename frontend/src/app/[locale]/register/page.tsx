import type { Metadata } from 'next';
import type { Locale } from 'next-intl';
import { getTranslations } from 'next-intl/server';

import { AuthForm } from '@/features/auth/auth-form';
import { first, type SearchParams } from '@/features/search/params';
import { safeReturnTo } from '@/lib/auth/return-to';

type Props = { params: Promise<{ locale: Locale }>; searchParams: Promise<SearchParams> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'auth' });
  return { title: t('registerTitle') };
}

export default async function Page({ searchParams }: Props) {
  return <AuthForm mode="register" returnTo={safeReturnTo(first((await searchParams).returnTo))} />;
}
