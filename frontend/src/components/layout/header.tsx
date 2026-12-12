import { getTranslations } from 'next-intl/server';

import { Logo } from '@/components/brand/logo';
import { Button, buttonVariants } from '@/components/ui/button';
import { logout } from '@/features/auth/actions';
import { Link } from '@/i18n/navigation';
import { getRefreshToken, isSignedIn } from '@/lib/auth/session';

import { LocaleSwitcher } from './locale-switcher';

export async function Header() {
  const t = await getTranslations('common');
  const signedIn = (await isSignedIn()) || (await getRefreshToken()) !== undefined;

  return (
    <header className="border-b border-gold">
      <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-4 px-4 py-4 sm:px-6">
        <Link href="/" aria-label={t('home')}>
          <Logo />
        </Link>
        <div className="flex flex-wrap items-center gap-x-6 gap-y-3">
          <nav aria-label={t('nav.main')} className="label-caps flex items-center gap-6">
            <Link href="/search" className="py-1 hover:text-primary">
              {t('nav.stays')}
            </Link>
            {signedIn && (
              <Link href="/account/bookings" className="py-1 hover:text-primary">
                {t('nav.myBookings')}
              </Link>
            )}
          </nav>
          <LocaleSwitcher />
          {signedIn ? (
            <form action={logout}>
              <Button type="submit" variant="secondary">
                {t('nav.signOut')}
              </Button>
            </form>
          ) : (
            <Link href="/login" className={buttonVariants({ variant: 'secondary' })}>
              {t('nav.signIn')}
            </Link>
          )}
        </div>
      </div>
    </header>
  );
}
