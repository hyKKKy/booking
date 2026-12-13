import { useTranslations } from 'next-intl';
import type { ReactNode } from 'react';

import { Link } from '@/i18n/navigation';
import type { ManagedHotel } from '@/lib/api/partner-queries';
import { cn } from '@/lib/utils';

import { StatusChip } from './status-chip';

const TABS = ['bookings', 'calendar', 'rooms', 'photos', 'settings', 'team'] as const;

export type Tab = (typeof TABS)[number];

export function PropertyShell({ hotel, tab, children }: { hotel: ManagedHotel; tab: Tab; children: ReactNode }) {
  const t = useTranslations('extranet');

  return (
    <div className="mx-auto flex max-w-6xl flex-col gap-6 px-4 py-8 sm:px-6">
      <div className="flex flex-col gap-2">
        <Link href="/extranet" className="label-caps self-start text-muted hover:text-ink">
          ← {t('myProperties')}
        </Link>
        <div className="flex flex-wrap items-center gap-3">
          <h1 className="text-3xl break-words">{hotel.name}</h1>
          <StatusChip status={hotel.status} />
        </div>
        {hotel.status === 'PendingReview' && <p className="text-sm text-warning">{t('pendingNote')}</p>}
        {hotel.status === 'Suspended' && <p className="text-sm text-danger">{t('suspendedNote')}</p>}
      </div>
      <nav aria-label={t('sections')} className="label-caps flex flex-wrap gap-x-6 gap-y-2 border-b border-line">
        {TABS.map((item) => (
          <Link
            key={item}
            href={`/extranet/properties/${hotel.id}/${item}`}
            aria-current={item === tab ? 'page' : undefined}
            className={cn('-mb-px border-b-2 py-2', item === tab ? 'border-gold text-ink' : 'border-transparent text-muted hover:text-ink')}
          >
            {t(`tabs.${item}`)}
          </Link>
        ))}
      </nav>
      {children}
    </div>
  );
}
