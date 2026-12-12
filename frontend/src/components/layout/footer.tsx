import { getTranslations } from 'next-intl/server';

import { Logo } from '@/components/brand/logo';

export async function Footer() {
  const t = await getTranslations('common');

  return (
    <footer className="bg-ink text-paper">
      <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-6 px-4 py-10 text-sm sm:px-6">
        <Logo tone="paper" className="text-2xl" />
        <p>{t('footer', { year: String(new Date().getUTCFullYear()) })}</p>
      </div>
    </footer>
  );
}
