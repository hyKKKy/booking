'use client';

import { useTranslations } from 'next-intl';
import { useActionState } from 'react';

import { Button, buttonVariants } from '@/components/ui/button';
import { EmptyState } from '@/components/ui/empty-state';
import { Notice } from '@/components/ui/notice';
import { Link } from '@/i18n/navigation';
import { useFragmentToken } from '@/lib/use-fragment-token';

import { confirmEmail, type ConfirmationState } from './confirmation-actions';

export function ConfirmEmail({ signedIn }: { signedIn: boolean }) {
  const token = useFragmentToken('bp_confirmation');
  // A new link starts afresh, without the outcome of the previous one.
  return <Confirmation key={token} token={token} signedIn={signedIn} />;
}

function Confirmation({ token, signedIn }: { token: string | null | undefined; signedIn: boolean }) {
  const t = useTranslations('auth.confirm');
  const errors = useTranslations('errors');
  const [state, action, pending] = useActionState<ConfirmationState, FormData>(confirmEmail, {});

  if (state.done) {
    return (
      <div className="flex flex-col items-start gap-4">
        <Notice>{t('done')}</Notice>
        <Link href="/" className={buttonVariants({ variant: 'link' })}>
          {t('continue')}
        </Link>
      </div>
    );
  }

  if (token === undefined) return <div aria-busy="true" className="h-40 bg-mist" />;
  if (token === null) return <EmptyState title={t('noLink')} />;

  if (!signedIn) {
    return (
      <div className="flex flex-col items-start gap-4">
        <p>{t('signInNote')}</p>
        <Link href={{ pathname: '/login', query: { returnTo: '/confirm-email' } }} className={buttonVariants({ variant: 'primary' })}>
          {t('signIn')}
        </Link>
      </div>
    );
  }

  // A button rather than confirming on load, so that opening the page changes nothing.
  return (
    <form action={action} className="flex flex-col items-start gap-4">
      {state.error && <Notice tone="error">{errors(state.error)}</Notice>}
      <p>{t('note')}</p>
      <input type="hidden" name="token" value={token} />
      <Button type="submit" disabled={pending}>
        {t('submit')}
      </Button>
    </form>
  );
}
