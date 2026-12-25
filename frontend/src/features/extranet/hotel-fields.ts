import type { ManagedHotel } from '@/lib/api/partner-queries';

import type { FieldSpec } from './partner-form';

type Label = (key: 'name' | 'city' | 'address' | 'description' | 'timeZone') => string;

const DEFAULT_TIME_ZONE = 'Europe/Kyiv';

// ICU leaves out UTC and still lists Kyiv under its old name. The API accepts any name its system knows.
const TIME_ZONES = ['UTC', ...Intl.supportedValuesOf('timeZone').map((zone) => (zone === 'Europe/Kiev' ? DEFAULT_TIME_ZONE : zone))];

/** The list of zones, always with the saved one: a select drops a value it does not offer. */
function timeZoneOptions(saved: string) {
  const zones = TIME_ZONES.includes(saved) ? TIME_ZONES : [saved, ...TIME_ZONES];
  return zones.map((zone) => ({ value: zone, label: zone }));
}

export function hotelFields(label: Label, hotel?: ManagedHotel): FieldSpec[] {
  return [
    { name: 'name', label: label('name'), value: hotel?.name, maxLength: 100 },
    { name: 'city', label: label('city'), value: hotel?.city, maxLength: 100 },
    { name: 'address', label: label('address'), value: hotel?.address, maxLength: 200, wide: true },
    {
      name: 'timeZoneId',
      label: label('timeZone'),
      type: 'select',
      value: hotel?.timeZoneId ?? DEFAULT_TIME_ZONE,
      options: timeZoneOptions(hotel?.timeZoneId ?? DEFAULT_TIME_ZONE),
      wide: true,
    },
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
