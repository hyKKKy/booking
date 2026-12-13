'use client';

import { useRouter } from 'next/navigation';
import { useTranslations } from 'next-intl';
import { useId, useState, type FormEvent } from 'react';

import { Button } from '@/components/ui/button';
import { Notice } from '@/components/ui/notice';
import { errorKey, type ErrorKey } from '@/lib/api/errors';
import { PHOTO_MAX_BYTES, PHOTO_TYPES } from '@/lib/photos';

export function UploadForm({ hotelId }: { hotelId: string }) {
  const t = useTranslations('extranet.photos');
  const errors = useTranslations('errors');
  const router = useRouter();
  const [outcome, setOutcome] = useState<ErrorKey | 'uploaded'>();
  const [pending, setPending] = useState(false);
  // Checked here as well, so that a large file is not sent just to be refused.
  const [tooLarge, setTooLarge] = useState(false);
  const id = useId();
  const error = tooLarge ? 'photoTooLarge' : outcome !== 'uploaded' ? outcome : undefined;

  async function upload(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = event.currentTarget;
    setPending(true);
    setOutcome(undefined);
    const response = await fetch(`/media/hotels/${hotelId}/upload`, { method: 'POST', body: new FormData(form) }).catch(
      () => null,
    );
    setPending(false);

    if (response?.ok) form.reset();
    setOutcome(
      response?.ok
        ? 'uploaded'
        : errorKey(response?.status ?? 503, {
            400: 'invalidPhoto',
            401: 'sessionRenewed',
            409: 'tooManyPhotos',
            413: 'photoTooLarge',
          }),
    );
    // Shows the new photo. After a 401 it also renews the session, or leads to the sign-in page.
    router.refresh();
  }

  return (
    <form onSubmit={upload} className="flex flex-col gap-3 border border-line p-4">
      {error && <Notice tone="error">{errors(error)}</Notice>}
      {!tooLarge && outcome === 'uploaded' && <Notice>{t('uploaded')}</Notice>}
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
