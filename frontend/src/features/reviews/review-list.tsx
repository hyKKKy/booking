import { getFormatter, getTranslations } from 'next-intl/server';

import { SectionHeading } from '@/components/ui/section-heading';
import type { Review, ReviewSummary } from '@/lib/api/queries';

export async function RatingLine({ summary }: { summary: ReviewSummary }) {
  const t = await getTranslations('reviews');
  const format = await getFormatter();
  if (summary.count === 0 || summary.average === null) return null;

  return (
    <p className="text-[15px]">
      <strong className="font-display text-xl">{format.number(summary.average, { minimumFractionDigits: 1, maximumFractionDigits: 1 })}</strong>
      <span className="text-muted"> / 5 · {t('count', { count: summary.count })}</span>
    </p>
  );
}

export async function ReviewList({ summary, reviews }: { summary: ReviewSummary; reviews: Review[] }) {
  const t = await getTranslations('reviews');
  const format = await getFormatter();

  return (
    <section className="flex flex-col gap-4">
      <SectionHeading>{t('title')}</SectionHeading>
      <RatingLine summary={summary} />
      {reviews.length === 0 ? (
        <p className="text-muted">{t('none')}</p>
      ) : (
        <ul className="flex flex-col border border-ink">
          {reviews.map((review) => (
            <li key={review.id} className="flex flex-col gap-1 border-b border-line p-4 last:border-b-0">
              <p className="flex flex-wrap items-baseline gap-x-3 text-sm">
                <strong className="break-words">{review.authorName}</strong>
                <span aria-label={t('ratingOf', { rating: review.rating })}>{review.rating} / 5</span>
                <span className="text-muted">{format.dateTime(new Date(review.createdAt), { dateStyle: 'medium' })}</span>
              </p>
              {review.comment && <p className="break-words whitespace-pre-line">{review.comment}</p>}
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
