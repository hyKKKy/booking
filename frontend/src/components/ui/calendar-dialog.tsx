'use client';

import { useTranslations } from 'next-intl';
import { useId, useLayoutEffect, useRef, type ReactNode } from 'react';

import { Button } from '@/components/ui/button';

type Props = { open: boolean; title: string; onClose: () => void; children: ReactNode };

// The native modal dialog keeps the focus inside, closes on Escape and returns the focus to the trigger.
export function CalendarDialog({ open, title, onClose, children }: Props) {
  const t = useTranslations('common.datePicker');
  const ref = useRef<HTMLDialogElement>(null);
  const titleId = useId();

  // A layout effect: the dialog has to be open before the calendar inside it moves the focus to a day.
  useLayoutEffect(() => {
    const dialog = ref.current;
    if (open && !dialog?.open) dialog?.showModal();
    if (!open && dialog?.open) dialog.close();
  }, [open]);

  return (
    <dialog
      ref={ref}
      aria-labelledby={titleId}
      onClose={onClose}
      // A click on the backdrop has the dialog itself as its target.
      onClick={(event) => event.target === event.currentTarget && onClose()}
      className="m-auto border border-ink bg-paper p-0 text-ink backdrop:bg-ink/50"
    >
      {open && (
        <div className="flex flex-col items-center gap-3 p-4">
          <h2 id={titleId} className="label-caps text-gold-ink">
            {title}
          </h2>
          {children}
          <Button variant="link" onClick={onClose}>
            {t('close')}
          </Button>
        </div>
      )}
    </dialog>
  );
}
