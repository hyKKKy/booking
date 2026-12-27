'use client';

import { useTranslations } from 'next-intl';
import { useActionState, useId, type ReactNode } from 'react';

import { Button } from '@/components/ui/button';
import { DateField } from '@/components/ui/date-field';
import { Field } from '@/components/ui/field';
import { Notice } from '@/components/ui/notice';
import { cn } from '@/lib/utils';

import type { FormState } from './actions';

export type FieldSpec = {
  name: string;
  label: string;
  type?: 'text' | 'email' | 'date' | 'textarea' | 'select';
  value?: string;
  options?: { value: string; label: string }[];
  inputMode?: 'numeric' | 'decimal';
  min?: string;
  max?: string;
  maxLength?: number;
  hint?: string;
  optional?: boolean;
  wide?: boolean;
};

type Props = {
  action: (state: FormState, formData: FormData) => Promise<FormState>;
  hidden?: Record<string, string>;
  fields?: FieldSpec[];
  submitLabel: string;
  /** What the button acts on, when the page has several with the same label. */
  context?: string;
  variant?: 'primary' | 'secondary';
  className?: string;
  children?: ReactNode;
};

function InviteLink({ path, emailed }: { path: string; emailed: boolean }) {
  const t = useTranslations('extranet.team');
  const id = useId();
  // Rendered only after the form was sent from the browser.
  const origin = typeof window === 'undefined' ? '' : window.location.origin;

  return (
    <div role="status" className="flex flex-col gap-1.5 border border-gold bg-gold-wash p-3">
      <label htmlFor={id} className="label-caps">
        {t('link')}
      </label>
      <input
        id={id}
        readOnly
        value={`${origin}${path}`}
        onFocus={(event) => event.target.select()}
        className="w-full border border-ink bg-paper p-2 text-sm"
      />
      <p className="text-[13px]">{t(emailed ? 'linkNoteEmailed' : 'linkNote')}</p>
    </div>
  );
}

/** A form of the extranet: fields described by the page, one server action, its errors and its result. */
export function PartnerForm({ action, hidden = {}, fields = [], submitLabel, context, variant = 'primary', className, children }: Props) {
  const t = useTranslations('extranet');
  const errors = useTranslations('errors');
  const [state, submit, pending] = useActionState<FormState, FormData>(action, {});
  const formId = useId();

  return (
    <form action={submit} noValidate className={cn('flex flex-col gap-4', className)}>
      {Object.entries(hidden).map(([name, value]) => (
        <input key={name} type="hidden" name={name} value={value} />
      ))}
      {state.error && <Notice tone="error">{errors(state.error)}</Notice>}
      {state.saved && !state.invitePath && <Notice>{t('saved')}</Notice>}
      {state.invitePath && <InviteLink path={state.invitePath} emailed={state.emailed === true} />}
      {children}
      {fields.length > 0 && (
        <div className="grid gap-4 sm:grid-cols-2">
          {fields.map((field) => {
            const key = state.fieldErrors?.[field.name];
            const error = key && t(`errors.${key}`);
            // React resets a form after its action, to these defaults.
            const value = state.values?.[field.name] ?? field.value ?? '';
            const wide = field.wide && 'sm:col-span-2';

            if (field.type === 'date') {
              return (
                <DateField
                  key={field.name}
                  className={cn(wide)}
                  label={field.label}
                  name={field.name}
                  min={field.min}
                  max={field.max}
                  required={!field.optional}
                  defaultValue={value}
                  resetKey={state}
                  hint={field.hint}
                  error={error}
                />
              );
            }

            if (field.type !== 'select' && field.type !== 'textarea') {
              return (
                <Field
                  key={field.name}
                  className={cn(wide)}
                  label={field.label}
                  name={field.name}
                  type={field.type ?? 'text'}
                  inputMode={field.inputMode}
                  min={field.min}
                  max={field.max}
                  maxLength={field.maxLength}
                  required={!field.optional}
                  defaultValue={value}
                  hint={field.hint}
                  error={error}
                />
              );
            }

            const id = `${formId}-${field.name}`;
            return (
              <div key={field.name} className={cn('flex flex-col gap-1.5', wide)}>
                <label htmlFor={id} className="label-caps text-muted">
                  {field.label}
                </label>
                {field.type === 'textarea' ? (
                  <textarea
                    id={id}
                    name={field.name}
                    rows={4}
                    maxLength={field.maxLength}
                    defaultValue={value}
                    aria-invalid={error ? true : undefined}
                    aria-describedby={error ? `${id}-error` : undefined}
                    className="w-full border border-ink bg-transparent p-2.5 aria-invalid:border-danger"
                  />
                ) : (
                  // The key remounts the list when the saved value changes; a select keeps its old default.
                  <select key={value} id={id} name={field.name} defaultValue={value} className="border border-ink bg-paper px-3 py-2.5 text-sm">
                    {field.options?.map((option) => (
                      <option key={option.value} value={option.value}>
                        {option.label}
                      </option>
                    ))}
                  </select>
                )}
                {error && (
                  <p id={`${id}-error`} className="text-[13px] text-danger">
                    {error}
                  </p>
                )}
              </div>
            );
          })}
        </div>
      )}
      <Button type="submit" variant={variant} disabled={pending} className="self-start" aria-label={context && `${submitLabel}: ${context}`}>
        {pending ? t('saving') : submitLabel}
      </Button>
    </form>
  );
}
