import type { routing } from '@/i18n/routing';

import type account from '../messages/en/account.json';
import type admin from '../messages/en/admin.json';
import type auth from '../messages/en/auth.json';
import type checkout from '../messages/en/checkout.json';
import type common from '../messages/en/common.json';
import type errors from '../messages/en/errors.json';
import type extranet from '../messages/en/extranet.json';
import type favorites from '../messages/en/favorites.json';
import type home from '../messages/en/home.json';
import type property from '../messages/en/property.json';
import type reviews from '../messages/en/reviews.json';
import type search from '../messages/en/search.json';

declare module 'next-intl' {
  interface AppConfig {
    Locale: (typeof routing.locales)[number];
    Messages: {
      account: typeof account;
      admin: typeof admin;
      auth: typeof auth;
      checkout: typeof checkout;
      common: typeof common;
      errors: typeof errors;
      extranet: typeof extranet;
      favorites: typeof favorites;
      home: typeof home;
      property: typeof property;
      reviews: typeof reviews;
      search: typeof search;
    };
  }
}
