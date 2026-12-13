'use client';

import { useFormatter, useTranslations } from 'next-intl';
import { useEffect, useState } from 'react';

import { buttonVariants } from '@/components/ui/button';
import { EmptyState } from '@/components/ui/empty-state';
import { Notice } from '@/components/ui/notice';
import { Link } from '@/i18n/navigation';

import { acceptInvitation, lookUpInvitation, type InvitationLookup } from './actions';
import { PartnerForm } from './partner-form';

const STORAGE_KEY = 'bp_invitation';

/**
 * The token arrives after "#", which browsers never send to a server, so it stays out of request logs.
 * It is kept for this tab, so that it survives signing in or signing up.
 */
export function Invitation({ signedIn }: { signedIn: boolean }) {
  const t = useTranslations('extranet');
  const errors = useTranslations('errors');
  const format = useFormatter();
  const [view, setView] = useState<{ token: string | null; lookup?: InvitationLookup }>();

  useEffect(() => {
    let ignore = false;

    async function read() {
      const fromLink = new URLSearchParams(window.location.hash.slice(1)).get('token');
      if (fromLink) {
        sessionStorage.setItem(STORAGE_KEY, fromLink);
        window.history.replaceState(null, '', window.location.pathname);
      }

      const token = sessionStorage.getItem(STORAGE_KEY);
      const lookup = token && signedIn ? await lookUpInvitation(token) : undefined;
      if (!ignore) setView({ token, lookup });
    }

    void read();
    // Another link opened in the same tab changes only the fragment.
    window.addEventListener('hashchange', read);
    return () => {
      ignore = true;
      window.removeEventListener('hashchange', read);
    };
  }, [signedIn]);

  if (!view) return <div aria-busy="true" className="h-40 bg-mist" />;

  const { token, lookup } = view;
  if (token && !signedIn) {
    const query = { returnTo: '/invitations' };
    return (
      <div className="flex flex-col items-start gap-4">
        <p>{t('invitation.signInNote')}</p>
        <Link href={{ pathname: '/login', query }} className={buttonVariants({ variant: 'primary' })}>
          {t('invitation.signIn')}
        </Link>
        <Link href={{ pathname: '/register', query }} className={buttonVariants({ variant: 'link' })}>
          {t('invitation.register')}
        </Link>
      </div>
    );
  }

  if (lookup?.error) return <Notice tone="error">{errors(lookup.error)}</Notice>;

  const invitation = lookup?.invitation;
  if (!token || !invitation) {
    return (
      <>
        <EmptyState title={t('invitation.invalid')} />
        <p className="text-center text-sm text-muted">{t('invitation.invalidNote')}</p>
      </>
    );
  }

  return (
    <section className="flex flex-col gap-4 border border-t-4 border-ink border-t-gold p-5">
      <div className="flex flex-col gap-1">
        <h2 className="text-2xl break-words">{invitation.hotelName}</h2>
        <p className="text-sm text-muted">{invitation.city}</p>
      </div>
      <p>{t('invitation.asRole', { role: t(`team.roles.${invitation.role}`) })}</p>
      <p className="text-sm text-muted">
        {t('invitation.expires', {
          date: format.dateTime(new Date(invitation.expiresAt), { day: 'numeric', month: 'long' }),
        })}
      </p>
      <PartnerForm action={acceptInvitation} hidden={{ token }} submitLabel={t('invitation.accept')} />
    </section>
  );
}
