import { useTranslations } from 'next-intl';

import type { HotelStatus } from '@/lib/api/partner-queries';
import { cn } from '@/lib/utils';

export function StatusChip({ status }: { status: HotelStatus }) {
  const t = useTranslations('extranet.hotelStatus');

  return (
    <span
      className={cn(
        'label-caps border px-3 py-1',
        status === 'Active' && 'border-success text-success',
        status === 'PendingReview' && 'border-warning text-warning',
        status === 'Suspended' && 'border-danger text-danger',
      )}
    >
      {t(status)}
    </span>
  );
}
