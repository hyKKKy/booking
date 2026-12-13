'use client';

import { useTranslations } from 'next-intl';
import { useActionState, useId, useState } from 'react';

import { Button } from '@/components/ui/button';
import { Notice } from '@/components/ui/notice';
import type { FormState } from '@/features/extranet/actions';
import { PHOTO_MAX_BYTES, PHOTO_TYPES } from '@/lib/photos';

import { uploadPhoto } from './actions';

export function UploadForm({ hotelId }: { hotelId: string }) {
  const t = useTranslations('extranet.photos');
  const errors = useTranslations('errors');
  const [state, submit, pending] = useActionState<FormState, FormData>(uploadPhoto, {});
  // Checked here as well: a request over the server's limit would fail without a message.
  const [tooLarge, setTooLarge] = useState(false);
  const id = useId();
  const error = tooLarge ? 'photoTooLarge' : state.error;

  return (
    <form action={submit} className="flex flex-col gap-3 border border-line p-4">
      <input type="hidden" name="hotelId" value={hotelId} />
      {error && <Notice tone="error">{errors(error)}</Notice>}
      {!tooLarge && state.saved && <Notice>{t('uploaded')}</Notice>}
      <label htmlFor={id} className="label-caps text-muted">
        {t('file')}
      </label>
      <input
        id={id}
        name="file"
        type="file"
        required
        accept={PHOTO_TYPES.join(',')}
        aria-describedby={`${id}-hint`}
        onChange={(event) => setTooLarge((event.target.files?.[0]?.size ?? 0) > PHOTO_MAX_BYTES)}
        className="text-sm"
      />
      <p id={`${id}-hint`} className="text-[13px] text-muted">
        {t('hint')}
      </p>
      <Button type="submit" disabled={pending || tooLarge} className="self-start">
        {pending ? t('uploading') : t('upload')}
      </Button>
    </form>
  );
}
