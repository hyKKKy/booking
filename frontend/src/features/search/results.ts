import { z } from 'zod';

import { first, type SearchParams } from './params';

export const PAGE_SIZE = 10;

const price = z.coerce.number().positive().finite().optional().catch(undefined);

// A broken filter in the URL is ignored rather than shown as an error.
const viewSchema = z.object({
  min: price,
  max: price,
  sort: z.enum(['price_asc', 'price_desc']).catch('price_asc'),
  page: z.coerce.number().int().min(1).catch(1),
});

export type View = z.infer<typeof viewSchema>;

export function parseView(params: SearchParams): View {
  const value = (key: string) => first(params[key]) || undefined;
  return viewSchema.parse({ min: value('min'), max: value('max'), sort: value('sort'), page: value('page') });
}

/** The API returns at most 100 results, so filtering, sorting and paging them here is enough. */
export function applyView<T extends { totalPrice: number }>(offers: T[], { min, max, sort, page }: View) {
  const matching = offers.filter(
    (offer) => (min === undefined || offer.totalPrice >= min) && (max === undefined || offer.totalPrice <= max),
  );
  // The API's order is cheapest first.
  const sorted = sort === 'price_desc' ? matching.toReversed() : matching;
  const pageCount = Math.max(Math.ceil(sorted.length / PAGE_SIZE), 1);
  const current = Math.min(page, pageCount);
  const start = (current - 1) * PAGE_SIZE;

  return { items: sorted.slice(start, start + PAGE_SIZE), start, total: sorted.length, page: current, pageCount };
}
