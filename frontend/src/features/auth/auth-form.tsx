'use client';

import { useTranslations } from 'next-intl';
import { useActionState } from 'react';

import { Button } from '@/components/ui/button';
import { Field } from '@/components/ui/field';
import { Notice } from '@/components/ui/notice';
import { Link } from '@/i18n/navigation';

import { login, register, type AuthState } from './actions';

export function AuthForm({ mode, returnTo }: { mode: 'login' | 'register'; returnTo: string }) {
  const t = useTranslations('auth');
  const errors = useTranslations('errors');
  const [state, action, pending] = useActionState<AuthState, FormData>(mode === 'login' ? login : register, {});
  const fieldError = (name: 'name' | 'email' | 'password') => {
    const key = state.fieldErrors?.[name];
    return key && t(`errors.${key}`);
  };

  return (
    <div className="mx-auto flex max-w-md flex-col gap-6 px-4 py-14">
      <h1 className="text-4xl">{t(mode === 'login' ? 'loginTitle' : 'registerTitle')}</h1>
      {state.error && <Notice tone="error">{errors(state.error)}</Notice>}
      <form action={action} noValidate className="flex flex-col gap-5">
        <input type="hidden" name="returnTo" value={returnTo} />
        {mode === 'register' && (
          <Field label={t('name')} name="name" autoComplete="name" defaultValue={state.values?.name} error={fieldError('name')} required />
        )}
        <Field label={t('email')} name="email" type="email" autoComplete="email" defaultValue={state.values?.email} error={fieldError('email')} required />
        <Field
          label={t('password')}
          name="password"
          type="password"
          autoComplete={mode === 'login' ? 'current-password' : 'new-password'}
          hint={mode === 'register' ? t('passwordHint') : undefined}
          error={fieldError('password')}
          required
        />
        {mode === 'login' && (
          <Link href="/forgot-password" className="text-sm text-muted underline decoration-gold decoration-2 underline-offset-4">
            {t('forgotLink')}
          </Link>
        )}
        <Button type="submit" disabled={pending}>
          {mode === 'login' ? t(pending ? 'loggingIn' : 'login') : t(pending ? 'registering' : 'register')}
        </Button>
      </form>
      <p className="flex flex-wrap items-center gap-2 text-sm text-muted">
        {t(mode === 'login' ? 'noAccount' : 'haveAccount')}
        <Link
          href={{ pathname: mode === 'login' ? '/register' : '/login', query: { returnTo } }}
          className="text-ink underline decoration-gold decoration-2 underline-offset-4"
        >
          {t(mode === 'login' ? 'register' : 'login')}
        </Link>
      </p>
    </div>
  );
}
