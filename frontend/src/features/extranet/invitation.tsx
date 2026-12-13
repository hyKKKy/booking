'use client';

import { useFormatter, useTranslations } from 'next-intl';
import { useEffect, useState } from 'react';

import { buttonVariants } from '@/components/ui/button';
import { EmptyState } from '@/components/ui/empty-state';
import { Notice } from '@/components/ui/notice';
import { Link } from '@/i18n/navigation';
import { useFragmentToken } from '@/lib/use-fragment-token';

import { acceptInvitation, lookUpInvitation, type InvitationLookup } from './actions';
import { PartnerForm } from './partner-form';

export function Invitation({ signedIn }: { signedIn: boolean }) {
  const t = useTranslations('extranet');
  const errors = useTranslations('errors');
  const format = useFormatter();
  const token = useFragmentToken('bp_invitation');
  const [found, setFound] = useState<{ token: string; lookup: InvitationLookup }>();

  useEffect(() => {
    if (!token || !signedIn) return;
    let ignore = false;
    void lookUpInvitation(token)
      .catch((): InvitationLookup => ({ error: 'unavailable' }))
      .then((lookup) => {
        if (!ignore) setFound({ token, lookup });
      });
    return () => {
      ignore = true;
    };
  }, [token, signedIn]);

  const lookup = found && found.token === token ? found.lookup : undefined;
  if (token === undefined || (token && signedIn && !lookup)) return <div aria-busy="true" className="h-40 bg-mist" />;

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
