'use client';

import { useTranslations } from 'next-intl';
import { useEffect, useSyncExternalStore } from 'react';

import { Button } from '@/components/ui/button';
import { useRouter } from '@/i18n/navigation';

import { formatCountdown, secondsLeft } from './rules';

function everySecond(onChange: () => void) {
  const timer = setInterval(onChange, 1000);
  return () => clearInterval(timer);
}

export function HoldBanner({ expiresAt }: { expiresAt: string }) {
  const t = useTranslations('checkout');
  const router = useRouter();
  // The server does not know the browser's clock, so the time appears after hydration.
  const seconds = useSyncExternalStore(everySecond, () => secondsLeft(expiresAt, Date.now()), () => null);
  const over = seconds === 0;

  // The API expires the booking within half a minute; ask again once that has surely happened.
  useEffect(() => {
    if (!over) return;
    const timer = setTimeout(() => router.refresh(), 35_000);
    return () => clearTimeout(timer);
  }, [over, router]);

  return (
    <div className="flex flex-wrap items-center justify-between gap-4 border-b-[3px] border-gold bg-ink p-5 text-paper">
      <div role="status" className="flex flex-col gap-1">
        <p className="label-caps text-gold-light">{t(over ? 'holdOver' : 'holdKicker')}</p>
        {!over && <p className="text-sm">{t('holdText')}</p>}
      </div>
      {over ? (
        <Button variant="secondary" onClick={() => router.refresh()}>
          {t('refresh')}
        </Button>
      ) : (
        // Not announced every second; the status text above is what screen readers get.
        <p role="timer" aria-live="off" className="font-display text-3xl tabular-nums">
          {seconds === null ? '—:—' : formatCountdown(seconds)}
        </p>
      )}
    </div>
  );
}
