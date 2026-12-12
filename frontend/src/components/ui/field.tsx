import { useId, type ComponentProps } from 'react';

import { cn } from '@/lib/utils';

type FieldProps = ComponentProps<'input'> & { label: string; error?: string; hint?: string };

export function Field({ label, error, hint, className, ...props }: FieldProps) {
  const id = useId();
  const descriptionId = `${id}-description`;
  const description = error ?? hint;

  return (
    <div className={cn('flex flex-col gap-1.5', className)}>
      <label htmlFor={id} className="label-caps text-muted">
        {label}
      </label>
      <input
        id={id}
        aria-invalid={error ? true : undefined}
        aria-describedby={description ? descriptionId : undefined}
        className="w-full min-w-0 border-0 border-b border-ink bg-transparent py-2.5 text-base focus:border-b-2 focus:border-gold aria-invalid:border-danger"
        {...props}
      />
      {description && (
        <p id={descriptionId} className={cn('text-[13px]', error ? 'text-danger' : 'text-muted')}>
          {description}
        </p>
      )}
    </div>
  );
}
