import { useFormatter, useTranslations } from 'next-intl';

import { toUtcDate, nightsBetween } from '@/lib/dates';
import { moneyFormat } from '@/lib/money';

type Props = {
  hotelName: string;
  roomName?: string;
  checkIn: string;
  checkOut: string;
  total: number;
};

export function StaySummary({ hotelName, roomName, checkIn, checkOut, total }: Props) {
  const t = useTranslations('checkout');
  const common = useTranslations('common');
  const format = useFormatter();
  const day = (date: string) =>
    format.dateTime(toUtcDate(date), { weekday: 'short', day: 'numeric', month: 'long', year: 'numeric' });

  return (
    <div className="flex flex-col gap-4 border border-t-4 border-ink border-t-gold p-6">
      <div className="flex flex-col gap-1">
        <p className="font-display text-xl break-words">{hotelName}</p>
        {roomName && <p className="text-sm break-words text-muted">{roomName}</p>}
      </div>
      <dl className="grid grid-cols-2 border-y border-line">
        <div className="py-3 pr-3">
          <dt className="label-caps text-muted">{t('checkIn')}</dt>
          <dd>{day(checkIn)}</dd>
        </div>
        <div className="border-l border-line py-3 pl-3">
          <dt className="label-caps text-muted">{t('checkOut')}</dt>
          <dd>{day(checkOut)}</dd>
        </div>
      </dl>
      <div className="flex flex-wrap items-baseline justify-between gap-3 border-t border-gold pt-3">
        <p className="label-caps">
          {t('total')} · {common('nights', { count: nightsBetween(checkIn, checkOut) })}
        </p>
        <p className="font-display text-3xl">{format.number(total, moneyFormat)}</p>
      </div>
    </div>
  );
}
