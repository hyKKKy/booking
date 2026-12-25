'use client';

import { useTranslations } from 'next-intl';
import { useActionState } from 'react';

import { Button, buttonVariants } from '@/components/ui/button';
import { EmptyState } from '@/components/ui/empty-state';
import { Field } from '@/components/ui/field';
import { Notice } from '@/components/ui/notice';
import { Link } from '@/i18n/navigation';
import { useFragmentToken } from '@/lib/use-fragment-token';

import { changePassword, requestPasswordReset, resetPassword, type PasswordState } from './password-actions';
import type { AuthErrorKey } from './schemas';

function useFieldError(state: PasswordState) {
  const t = useTranslations('auth.errors');
  return (name: keyof NonNullable<PasswordState['fieldErrors']>) => {
    const key: AuthErrorKey | undefined = state.fieldErrors?.[name];
    return key && t(key);
  };
}

export function ForgotPasswordForm() {
  const t = useTranslations('auth.forgot');
  const auth = useTranslations('auth');
  const errors = useTranslations('errors');
  const [state, action, pending] = useActionState<PasswordState, FormData>(requestPasswordReset, {});
  const fieldError = useFieldError(state);

  if (state.done) {
    return (
      <div className="flex flex-col items-start gap-4">
        <Notice>{t('sent')}</Notice>
        <Link href="/login" className={buttonVariants({ variant: 'link' })}>
          {t('backToLogin')}
        </Link>
      </div>
    );
  }

  return (
    <form action={action} noValidate className="flex flex-col gap-5">
      {state.error && <Notice tone="error">{errors(state.error)}</Notice>}
      <p className="text-muted">{t('note')}</p>
      <Field
        label={auth('email')}
        name="email"
        type="email"
        autoComplete="email"
        defaultValue={state.values?.email}
        error={fieldError('email')}
        required
      />
      <Button type="submit" disabled={pending}>
        {t(pending ? 'sending' : 'submit')}
      </Button>
    </form>
  );
}

export function ResetPasswordForm() {
  const token = useFragmentToken('bp_password_reset');
  // A new link starts afresh, without the outcome of the previous one.
  return <Reset key={token} token={token} />;
}

function Reset({ token }: { token: string | null | undefined }) {
  const t = useTranslations('auth.reset');
  const auth = useTranslations('auth');
  const errors = useTranslations('errors');
  const [state, action, pending] = useActionState<PasswordState, FormData>(resetPassword, {});
  const fieldError = useFieldError(state);

  if (state.done) {
    return (
      <div className="flex flex-col items-start gap-4">
        <Notice>{t('done')}</Notice>
        <Link href="/login" className={buttonVariants({ variant: 'primary' })}>
          {auth('login')}
        </Link>
      </div>
    );
  }

  if (token === undefined) return <div aria-busy="true" className="h-40 bg-mist" />;
  if (token === null) return <EmptyState title={t('noLink')} />;

  return (
    <form action={action} noValidate className="flex flex-col gap-5">
      {state.error && <Notice tone="error">{errors(state.error)}</Notice>}
      <input type="hidden" name="token" value={token} />
      <Field
        label={t('newPassword')}
        name="password"
        type="password"
        autoComplete="new-password"
        hint={auth('passwordHint')}
        error={fieldError('password')}
        required
      />
      <Button type="submit" disabled={pending}>
        {t(pending ? 'saving' : 'submit')}
      </Button>
    </form>
  );
}

export function ChangePasswordForm() {
  const t = useTranslations('auth.change');
  const auth = useTranslations('auth');
  const errors = useTranslations('errors');
  const [state, action, pending] = useActionState<PasswordState, FormData>(changePassword, {});
  const fieldError = useFieldError(state);

  return (
    <form action={action} noValidate className="flex flex-col gap-5">
      {state.done && <Notice>{t('done')}</Notice>}
      {state.error && <Notice tone="error">{errors(state.error)}</Notice>}
      <Field
        label={t('current')}
        name="currentPassword"
        type="password"
        autoComplete="current-password"
        error={fieldError('currentPassword')}
        required
      />
      <Field
        label={t('new')}
        name="newPassword"
        type="password"
        autoComplete="new-password"
        hint={auth('passwordHint')}
        error={fieldError('newPassword')}
        required
      />
      <p className="text-sm text-muted">{t('note')}</p>
      <Button type="submit" disabled={pending}>
        {t(pending ? 'saving' : 'submit')}
      </Button>
    </form>
  );
}
