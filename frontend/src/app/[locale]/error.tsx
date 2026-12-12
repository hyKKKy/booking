'use client';

import { CircleAlert } from 'lucide-react';
import { useTranslations } from 'next-intl';

import { Button } from '@/components/ui/button';

export default function ErrorPage({ reset }: { error: Error; reset: () => void }) {
  const t = useTranslations('common');

  return (
    <div role="alert" className="mx-auto flex max-w-xl flex-col items-center gap-5 px-4 py-20 text-center">
      <CircleAlert aria-hidden="true" strokeWidth={1.5} className="size-8 text-danger" />
      <p className="font-display text-2xl">{t('somethingWrong')}</p>
      <Button onClick={reset}>{t('retry')}</Button>
    </div>
  );
}
