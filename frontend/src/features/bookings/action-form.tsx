'use client';

import { useTranslations } from 'next-intl';
import { useActionState, type ReactNode } from 'react';

import { Button } from '@/components/ui/button';
import { Notice } from '@/components/ui/notice';

import type { ActionState } from './actions';

type Props = {
  action: (state: ActionState, formData: FormData) => Promise<ActionState>;
  fields: Record<string, string>;
  label: string;
  pendingLabel: string;
  variant?: 'primary' | 'secondary';
  children?: ReactNode;
};

/** A booking action as a form: it cannot be sent twice while it runs, and shows why it failed. */
export function ActionForm({ action, fields, label, pendingLabel, variant = 'primary', children }: Props) {
  const errors = useTranslations('errors');
  const [state, submit, pending] = useActionState<ActionState, FormData>(action, {});

  return (
    <form action={submit} className="flex flex-col gap-3">
      {Object.entries(fields).map(([name, value]) => (
        <input key={name} type="hidden" name={name} value={value} />
      ))}
      {state.error && <Notice tone="error">{errors(state.error)}</Notice>}
      {children}
      <Button type="submit" variant={variant} disabled={pending}>
        {pending ? pendingLabel : label}
      </Button>
    </form>
  );
}
