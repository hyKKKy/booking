'use client';

import { Heart } from 'lucide-react';
import { useTranslations } from 'next-intl';
import { useActionState } from 'react';

import { Button } from '@/components/ui/button';
import { Notice } from '@/components/ui/notice';

import { toggleFavorite, type FavoriteState } from './actions';

export function FavoriteButton({ hotelId, saved }: { hotelId: string; saved: boolean }) {
  const t = useTranslations('favorites');
  const errors = useTranslations('errors');
  const [state, action, pending] = useActionState<FavoriteState, FormData>(toggleFavorite, {});

  return (
    <form action={action} className="flex flex-col items-start gap-2">
      <input type="hidden" name="hotelId" value={hotelId} />
      <input type="hidden" name="saved" value={String(saved)} />
      {state.error && <Notice tone="error">{errors(state.error)}</Notice>}
      <Button type="submit" variant="secondary" disabled={pending} aria-pressed={saved}>
        <Heart aria-hidden="true" strokeWidth={1.5} className={saved ? 'size-4 fill-current' : 'size-4'} />
        {t(saved ? 'remove' : 'save')}
      </Button>
    </form>
  );
}
