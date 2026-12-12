import { cva, type VariantProps } from 'class-variance-authority';
import type { ComponentProps } from 'react';

import { cn } from '@/lib/utils';

export const buttonVariants = cva(
  'label-caps inline-flex min-h-11 cursor-pointer items-center justify-center gap-2 text-center transition-colors disabled:cursor-not-allowed disabled:bg-mist disabled:text-muted disabled:shadow-none',
  {
    variants: {
      variant: {
        // clip-path cuts the focus outline off, so focus repeats the hover fill.
        primary:
          'chamfer bg-ink px-8 py-4 tracking-(--tracking-button) text-gold-light enabled:hover:bg-gold enabled:hover:text-ink focus-visible:bg-gold focus-visible:text-ink [a&]:hover:bg-gold [a&]:hover:text-ink',
        cta: 'min-h-16 bg-gold px-10 tracking-(--tracking-button) text-ink hover:bg-ink hover:text-gold-light',
        secondary:
          'border border-ink bg-paper px-5 py-3 text-ink shadow-[inset_0_0_0_3px_#fff,inset_0_0_0_4px_var(--color-gold)] enabled:hover:bg-ink enabled:hover:text-gold-light [a&]:hover:bg-ink [a&]:hover:text-gold-light',
        link: 'min-h-6 text-ink underline decoration-gold decoration-2 underline-offset-[5px] hover:text-primary',
      },
    },
    defaultVariants: { variant: 'primary' },
  },
);

type ButtonProps = ComponentProps<'button'> & VariantProps<typeof buttonVariants>;

export function Button({ className, variant, type = 'button', ...props }: ButtonProps) {
  return <button type={type} className={cn(buttonVariants({ variant }), className)} {...props} />;
}
