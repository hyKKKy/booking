import { hasLocale } from 'next-intl';
import { getRequestConfig } from 'next-intl/server';

import { loadMessages } from './messages';
import { routing } from './routing';

export default getRequestConfig(async ({ requestLocale }) => {
  const requested = await requestLocale;
  const locale = hasLocale(routing.locales, requested) ? requested : routing.defaultLocale;

  // Stay dates are calendar dates: formatting them in UTC never shifts the day.
  return { locale, messages: await loadMessages(locale), timeZone: 'UTC' };
});
