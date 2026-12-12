import { clsx, type ClassValue } from 'clsx';
import { extendTailwindMerge } from 'tailwind-merge';

// Without this, tailwind-merge would drop the custom utility next to a text colour.
const twMerge = extendTailwindMerge<'label-caps'>({ extend: { classGroups: { 'label-caps': ['label-caps'] } } });

export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs));
}
