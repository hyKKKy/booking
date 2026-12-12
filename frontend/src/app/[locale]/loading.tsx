import { useTranslations } from 'next-intl';

export default function Loading() {
  const t = useTranslations('common');

  return (
    <div role="status" className="mx-auto flex max-w-6xl flex-col gap-4 px-4 py-10 sm:px-6">
      <span className="sr-only">{t('loading')}</span>
      <div className="h-10 w-2/3 bg-mist" />
      <div className="h-44 bg-mist" />
      <div className="h-44 bg-mist" />
    </div>
  );
}
