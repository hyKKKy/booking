import type { ReactNode } from 'react';

export function SectionHeading({ children, aside }: { children: ReactNode; aside?: ReactNode }) {
  return (
    <div className="flex items-center gap-4">
      <h2 className="text-[26px] text-ink">{children}</h2>
      <span aria-hidden="true" className="h-px min-w-6 flex-1 bg-gold" />
      {aside && <span className="label-caps text-muted">{aside}</span>}
    </div>
  );
}
