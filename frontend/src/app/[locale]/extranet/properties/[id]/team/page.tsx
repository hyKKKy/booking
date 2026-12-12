import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { EmptyState } from '@/components/ui/empty-state';
import { Notice } from '@/components/ui/notice';
import { loadManagedHotel } from '@/features/extranet/access';
import { addMember, removeMember } from '@/features/extranet/actions';
import { PartnerForm } from '@/features/extranet/partner-form';
import { PropertyShell } from '@/features/extranet/property-shell';
import { getMembers } from '@/lib/api/partner-queries';
import { signedInRead } from '@/lib/auth/session';

export default async function TeamPage({ params }: { params: Promise<{ locale: Locale; id: string }> }) {
  const { locale, id } = await params;
  setRequestLocale(locale);
  const path = `/extranet/properties/${id}/team`;
  const { hotel } = await loadManagedHotel(locale, id, path);
  const members = await signedInRead(getMembers(id), locale, path);
  const t = await getTranslations('extranet');

  return (
    <PropertyShell hotel={hotel} tab="team">
      {members === null ? (
        <Notice>{t('team.ownersOnly')}</Notice>
      ) : (
        <>
          {members.length === 0 ? (
            <EmptyState title={t('team.empty')} />
          ) : (
            <ul className="flex flex-col border border-ink">
              {members.map((member) => (
                <li key={member.userId} className="flex flex-wrap items-start justify-between gap-4 border-b border-line p-4 last:border-b-0">
                  <div className="flex min-w-0 flex-col">
                    <p className="font-semibold break-words">{member.name}</p>
                    <p className="text-sm break-all text-muted">{member.email}</p>
                    <p className="label-caps text-gold-ink">{t(`team.roles.${member.role}`)}</p>
                  </div>
                  <details className="ml-auto">
                    <summary className="label-caps cursor-pointer py-1">{t('team.remove')}</summary>
                    <div className="pt-2">
                      <PartnerForm
                        action={removeMember}
                        hidden={{ hotelId: hotel.id, userId: member.userId }}
                        submitLabel={t('team.removeConfirm', { name: member.name })}
                        variant="secondary"
                      />
                    </div>
                  </details>
                </li>
              ))}
            </ul>
          )}
          <section aria-label={t('team.add')} className="flex max-w-2xl flex-col gap-4 border border-t-4 border-ink border-t-gold p-5">
            <h2 className="text-xl">{t('team.add')}</h2>
            <p className="text-sm text-muted">{t('team.addNote')}</p>
            <PartnerForm
              action={addMember}
              hidden={{ hotelId: hotel.id }}
              fields={[
                { name: 'email', label: t('fields.email'), type: 'email' },
                {
                  name: 'role',
                  label: t('fields.role'),
                  type: 'select',
                  value: 'Manager',
                  options: (['Manager', 'Owner'] as const).map((role) => ({ value: role, label: t(`team.roles.${role}`) })),
                },
              ]}
              submitLabel={t('team.addSubmit')}
            />
          </section>
        </>
      )}
    </PropertyShell>
  );
}
