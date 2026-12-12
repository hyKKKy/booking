import { useTranslations } from 'next-intl';

import { buttonVariants } from '@/components/ui/button';
import { EmptyState } from '@/components/ui/empty-state';
import { Link } from '@/i18n/navigation';

export default function NotFound() {
  const t = useTranslations('common');

  return (
    <div className="mx-auto max-w-xl px-4 py-20">
      <EmptyState
        title={t('notFound')}
        action={
          <Link href="/" className={buttonVariants({ variant: 'link' })}>
            {t('back')}
          </Link>
        }
      />
    </div>
  );
}
