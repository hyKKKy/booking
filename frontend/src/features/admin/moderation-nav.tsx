import { useTranslations } from 'next-intl';

import { Link } from '@/i18n/navigation';
import { cn } from '@/lib/utils';

const SECTIONS = [
  { key: 'properties', href: '/admin/moderation' },
  { key: 'photos', href: '/admin/photos' },
  { key: 'audit', href: '/admin/audit' },
] as const;

export function ModerationNav({ current }: { current: (typeof SECTIONS)[number]['key'] }) {
  const t = useTranslations('admin');

  return (
    <nav aria-label={t('sections')} className="label-caps flex gap-x-6">
      {SECTIONS.map(({ key, href }) => (
        <Link
          key={key}
          href={href}
          aria-current={key === current ? 'page' : undefined}
          className={cn('py-1', key === current ? 'text-ink underline decoration-gold decoration-2 underline-offset-[5px]' : 'text-muted')}
        >
          {t(`nav.${key}`)}
        </Link>
      ))}
    </nav>
  );
}
