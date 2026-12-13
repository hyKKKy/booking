import { useTranslations } from 'next-intl';

import type { PhotoStatus } from '@/lib/api/queries';
import { cn } from '@/lib/utils';

const tones: Record<PhotoStatus, string> = {
  Pending: 'border-warning text-warning',
  Approved: 'border-success text-success',
  Rejected: 'border-danger text-danger',
};

export function PhotoStatusChip({ status }: { status: PhotoStatus }) {
  const t = useTranslations('extranet.photos.status');
  return <span className={cn('label-caps border px-2 py-0.5', tones[status])}>{t(status)}</span>;
}
