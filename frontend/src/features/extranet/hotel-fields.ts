import type { ManagedHotel } from '@/lib/api/partner-queries';

import type { FieldSpec } from './partner-form';

type Label = (key: 'name' | 'city' | 'address' | 'description') => string;

export function hotelFields(label: Label, hotel?: ManagedHotel): FieldSpec[] {
  return [
    { name: 'name', label: label('name'), value: hotel?.name, maxLength: 100 },
    { name: 'city', label: label('city'), value: hotel?.city, maxLength: 100 },
    { name: 'address', label: label('address'), value: hotel?.address, maxLength: 200, wide: true },
    {
      name: 'description',
      label: label('description'),
      type: 'textarea',
      value: hotel?.description ?? '',
      maxLength: 500,
      optional: true,
      wide: true,
    },
  ];
}
