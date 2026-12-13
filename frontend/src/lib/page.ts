/** A page number from the URL, inside the range the API accepts. */
export function parsePage(value: string | undefined) {
  const page = Number(value);
  return Number.isInteger(page) && page >= 1 && page <= 100_000 ? page : 1;
}

/** Where to send a reader whose page no longer exists, for example after the last item on it left the list. */
export function pageAfterEnd(page: number, totalCount: number, pageSize: number) {
  const last = Math.ceil(totalCount / pageSize);
  return last > 0 && page > last ? last : null;
}
