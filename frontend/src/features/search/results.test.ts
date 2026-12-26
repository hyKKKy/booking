import { describe, expect, it } from 'vitest';

import { applyView, parseView } from './results';

const offers = Array.from({ length: 23 }, (_, index) => ({ totalPrice: (index + 1) * 100 }));

describe('search results view', () => {
  it('pages the results and numbers them continuously', () => {
    const view = applyView(offers, parseView({ page: '3' }));

    expect(view).toMatchObject({ start: 20, total: 23, page: 3, pageCount: 3 });
    expect(view.items).toHaveLength(3);
  });

  it('filters by the price of the whole stay, ends included', () => {
    const view = applyView(offers, parseView({ min: '200', max: '400' }));

    expect(view.items.map((offer) => offer.totalPrice)).toEqual([200, 300, 400]);
  });

  it('can show the most expensive first without changing the input', () => {
    const view = applyView(offers, parseView({ sort: 'price_desc' }));

    expect(view.items[0].totalPrice).toBe(2300);
    expect(offers[0].totalPrice).toBe(100);
  });

  it('puts the best rated first, then the more reviewed, and the unrated last', () => {
    const rated = [
      { totalPrice: 100, averageRating: null, reviewCount: 0 },
      { totalPrice: 200, averageRating: 4.5, reviewCount: 2 },
      { totalPrice: 300, averageRating: 4.5, reviewCount: 9 },
      { totalPrice: 400, averageRating: 5, reviewCount: 1 },
    ];

    const view = applyView(rated, parseView({ sort: 'rating_desc' }));

    expect(view.items.map((offer) => offer.totalPrice)).toEqual([400, 300, 200, 100]);
  });

  it('ignores broken values in the URL', () => {
    expect(parseView({ min: 'abc', max: '', sort: 'x', page: '-1' })).toEqual({
      min: undefined,
      max: undefined,
      sort: 'price_asc',
      page: 1,
    });
  });

  it('shows the last page when the URL asks for one past the end', () => {
    expect(applyView(offers, parseView({ page: '99' })).page).toBe(3);
  });
});
