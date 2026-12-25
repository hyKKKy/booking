import { getTranslations } from 'next-intl/server';

import { Logo } from '@/components/brand/logo';
import { Button, buttonVariants } from '@/components/ui/button';
import { logout } from '@/features/auth/actions';
import { EmailBanner } from '@/features/auth/email-banner';
import { Link } from '@/i18n/navigation';
import { getCurrentUser } from '@/lib/api/partner-queries';
import { getRefreshToken, isSignedIn } from '@/lib/auth/session';

import { LocaleSwitcher } from './locale-switcher';

export async function Header() {
  const t = await getTranslations('common');
  const hasToken = await isSignedIn();
  const signedIn = hasToken || (await getRefreshToken()) !== undefined;
  // Only decides whether to show a link; if the API cannot say, the header still renders.
  const user = hasToken ? await getCurrentUser().catch(() => null) : null;

  return (
    <header className="border-b border-gold">
      <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-4 px-4 py-4 sm:px-6">
        <Link href="/" aria-label={t('home')}>
          <Logo />
        </Link>
        <div className="flex flex-wrap items-center gap-x-6 gap-y-3">
          <nav aria-label={t('nav.main')} className="label-caps flex flex-wrap items-center gap-x-6 gap-y-1">
            <Link href="/search" className="py-1 hover:text-primary">
              {t('nav.stays')}
            </Link>
            <Link href="/extranet" className="py-1 hover:text-primary">
              {t('nav.partners')}
            </Link>
            {user?.isAdmin && (
              <Link href="/admin/moderation" className="py-1 hover:text-primary">
                {t('nav.admin')}
              </Link>
            )}
            {signedIn && (
              <Link href="/account/bookings" className="py-1 hover:text-primary">
                {t('nav.myBookings')}
              </Link>
            )}
            {signedIn && (
              <Link href="/account/favorites" className="py-1 hover:text-primary">
                {t('nav.favorites')}
              </Link>
            )}
            {signedIn && (
              <Link href="/account/password" className="py-1 hover:text-primary">
                {t('nav.password')}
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
      {user && !user.emailConfirmed && <EmailBanner email={user.email} />}
    </header>
  );
}
