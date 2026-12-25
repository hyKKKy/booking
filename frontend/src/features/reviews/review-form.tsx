'use client';

import { useTranslations } from 'next-intl';
import { useActionState } from 'react';

import { Button } from '@/components/ui/button';
import { Notice } from '@/components/ui/notice';

import { submitReview, type ReviewState } from './actions';

const RATINGS = [1, 2, 3, 4, 5] as const;

export function ReviewForm({ bookingId }: { bookingId: string }) {
  const t = useTranslations('reviews');
  const errors = useTranslations('errors');
  const [state, action, pending] = useActionState<ReviewState, FormData>(submitReview, {});

  return (
    <form action={action} className="flex flex-col gap-4 border border-line p-4">
      <h2 className="font-display text-xl">{t('formTitle')}</h2>
      <input type="hidden" name="bookingId" value={bookingId} />
      {state.error && <Notice tone="error">{errors(state.error)}</Notice>}
      {state.invalid && <Notice tone="error">{t('invalid')}</Notice>}
      <fieldset className="flex flex-col gap-2">
        <legend className="label-caps text-muted">{t('rating')}</legend>
        <div className="flex flex-wrap gap-4">
          {RATINGS.map((value) => (
            <label key={value} className="flex items-center gap-1.5">
              <input type="radio" name="rating" value={value} required />
              <span>{value}</span>
            </label>
          ))}
        </div>
      </fieldset>
      <label className="flex flex-col gap-1.5">
        <span className="label-caps text-muted">{t('comment')}</span>
        <textarea
          name="comment"
          rows={4}
          maxLength={1000}
          className="w-full border border-ink bg-transparent p-2.5 text-base focus:border-gold"
        />
      </label>
      <Button type="submit" disabled={pending}>
        {t(pending ? 'sending' : 'submit')}
      </Button>
    </form>
  );
}
