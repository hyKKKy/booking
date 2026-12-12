import { cn } from '@/lib/utils';

// The crown sits above the capital K; its jewels are left out because they turn to noise at header size.
export function Logo({ className, tone = 'ink' }: { className?: string; tone?: 'ink' | 'paper' }) {
  return (
    <span
      className={cn(
        'inline-block pt-3 font-display text-3xl leading-none font-bold whitespace-nowrap',
        tone === 'ink' ? 'text-ink' : 'text-paper',
        className,
      )}
    >
      Boo
      <span className="relative inline-block">
        K
        <svg aria-hidden="true" viewBox="0 0 48 34" className="absolute -top-[11px] left-1/2 h-[13px] w-[18px] -translate-x-1/2 text-gold">
          <path d="M5 28 L8 10 L17 19 L24 5 L31 19 L40 10 L43 28 Z" fill="currentColor" />
          <rect x="5" y="29" width="38" height="4" rx="1.5" fill="currentColor" />
        </svg>
      </span>
      ing
    </span>
  );
}
