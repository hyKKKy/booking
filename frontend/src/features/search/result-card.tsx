import Image from 'next/image';
import { useFormatter, useTranslations } from 'next-intl';

import { buttonVariants } from '@/components/ui/button';
import { Link } from '@/i18n/navigation';
import type { RoomOffer } from '@/lib/api/queries';
import { moneyFormat } from '@/lib/money';
import { photoUrl } from '@/lib/photos';

import { stayQuery, type Stay } from './params';

export function ResultCard({ offer, stay, position }: { offer: RoomOffer; stay: Stay; position: number }) {
  const t = useTranslations('search');
  const common = useTranslations('common');
  const reviews = useTranslations('reviews');
  const format = useFormatter();

  return (
    <article className="flex flex-wrap justify-between gap-4 border border-line p-5 transition-colors hover:border-gold md:p-6">
      {offer.coverPhotoId && (
        // Decorative here: the name of the hotel stands next to it.
        <Image
          src={photoUrl(offer.hotelId, offer.coverPhotoId, 'thumbnail')}
          alt=""
          width={480}
          height={360}
          unoptimized
          className="aspect-4/3 w-full object-cover sm:w-48 sm:self-start"
        />
      )}
      <div className="flex min-w-0 flex-1 basis-64 flex-col gap-1.5">
        <p className="label-caps text-muted">
          {String(position).padStart(2, '0')} · {offer.address}
        </p>
        <h2 className="text-2xl break-words">{offer.hotelName}</h2>
        {offer.averageRating !== null && (
          <p className="text-sm">
            <strong className="font-display text-lg">
              {format.number(offer.averageRating, { minimumFractionDigits: 1, maximumFractionDigits: 1 })}
            </strong>
            <span className="text-muted"> / 5 · {reviews('count', { count: offer.reviewCount })}</span>
          </p>
        )}
        <p className="text-sm">
          {offer.roomTypeName} · {t('capacity', { count: offer.capacity })}
        </p>
        {offer.description && <p className="text-sm break-words text-muted">{offer.description}</p>}
        {offer.availableRooms <= 3 && <p className="label-caps text-warning">{t('left', { count: offer.availableRooms })}</p>}
      </div>
      <div className="ml-auto flex flex-col items-end justify-between gap-3">
        <p className="flex flex-col items-end">
          <span className="font-display text-3xl">{format.number(offer.totalPrice, moneyFormat)}</span>
          <span className="label-caps text-muted">{common('forStay', { count: offer.nights.length })}</span>
        </p>
        <Link
          href={{ pathname: `/properties/${offer.hotelId}`, query: { ...stayQuery(stay), room: offer.roomTypeId } }}
          aria-label={`${t('view')}: ${offer.hotelName}, ${offer.roomTypeName}`}
          className={buttonVariants({ variant: 'primary' })}
        >
          {t('view')}
        </Link>
      </div>
    </article>
  );
}
