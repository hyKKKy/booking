import { CircleAlert, Info } from 'lucide-react';
import type { ReactNode } from 'react';

import { cn } from '@/lib/utils';

export function Notice({ tone = 'info', children }: { tone?: 'info' | 'error'; children: ReactNode }) {
  const Icon = tone === 'error' ? CircleAlert : Info;

  return (
    <div
      role={tone === 'error' ? 'alert' : 'status'}
      className={cn(
        'flex items-start gap-3 border p-4 text-sm',
        tone === 'error' ? 'border-danger text-danger' : 'border-gold bg-gold-wash text-ink',
      )}
    >
      <Icon aria-hidden="true" strokeWidth={1.5} className="mt-0.5 size-4 shrink-0" />
      <div>{children}</div>
    </div>
  );
}
