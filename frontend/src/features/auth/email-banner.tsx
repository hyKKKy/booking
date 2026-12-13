'use client';

import { useTranslations } from 'next-intl';
import { useActionState } from 'react';

import { Button } from '@/components/ui/button';

import { sendConfirmation, type ConfirmationState } from './confirmation-actions';

/** Shown on every page until the address is confirmed. */
export function EmailBanner({ email }: { email: string }) {
  const t = useTranslations('auth.confirm');
  const errors = useTranslations('errors');
  const [state, action, pending] = useActionState<ConfirmationState>(sendConfirmation, {});

  return (
    <div className="border-b border-gold bg-gold-wash">
      <form action={action} className="mx-auto flex max-w-6xl flex-wrap items-center gap-x-4 gap-y-1 px-4 py-2 text-sm sm:px-6">
        <p className="break-words">{t('banner', { email })}</p>
        <Button type="submit" variant="link" disabled={pending}>
          {t('resend')}
        </Button>
        <p role="status" className={state.error ? 'text-danger' : undefined}>
          {state.error ? errors(state.error) : state.done ? t('sent') : ''}
        </p>
      </form>
    </div>
  );
}
