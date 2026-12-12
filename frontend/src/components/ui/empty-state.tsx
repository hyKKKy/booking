import type { ReactNode } from 'react';

import { Diamond } from './diamond';

export function EmptyState({ title, action }: { title: string; action?: ReactNode }) {
  return (
    <div className="flex flex-col items-center gap-4 border border-line px-6 py-14 text-center">
      <Diamond size={14} />
      <p className="font-display text-xl">{title}</p>
      {action}
    </div>
  );
}
