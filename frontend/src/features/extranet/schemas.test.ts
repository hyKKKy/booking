import { describe, expect, it } from 'vitest';

import { invitationToken, inviteSchema, roomTypeSchema, setPricesSchema } from './schemas';

const roomTypeId = '3f2b6c1e-8a44-4f4e-9d0a-1c2b3a4d5e6f';
const type = { name: 'Double', capacity: '2', basePrice: '1500', description: '' };
const nights = { roomTypeId, from: '2027-01-10', lastNight: '2027-01-12', price: '1800' };

const issues = (result: { error?: { issues: { message: string }[] } }) => result.error?.issues.map((issue) => issue.message);

describe('price', () => {
  it('accepts a decimal comma and two decimals', () => {
    expect(roomTypeSchema.parse({ ...type, basePrice: '1500,50' }).basePrice).toBe(1500.5);
  });

  it.each(['', '0', '-5', '1.234', '100000.01', '1e3', 'ten'])('refuses %j', (basePrice) => {
    expect(issues(roomTypeSchema.safeParse({ ...type, basePrice }))).toContain('price');
  });
});

describe('capacity', () => {
  it.each(['', 'abc', '2x', '1,5', '11'])('refuses %j with its own message', (capacity) => {
    expect(issues(roomTypeSchema.safeParse({ ...type, capacity }))).toEqual(['capacity']);
  });
});

describe('setPricesSchema', () => {
  it('accepts one night', () => {
    expect(setPricesSchema.safeParse({ ...nights, lastNight: nights.from }).success).toBe(true);
  });

  it.each([
    ['ends before it starts', '2027-01-09'],
    ['is longer than 366 nights', '2028-01-11'],
  ])('refuses a range that %s', (_, lastNight) => {
    expect(issues(setPricesSchema.safeParse({ ...nights, lastNight }))).toEqual(['range']);
  });

  it('asks for a date when one is missing', () => {
    expect(issues(setPricesSchema.safeParse({ ...nights, from: '' }))).toContain('date');
  });
});

describe('invitationToken', () => {
  it('accepts only what the API issues', () => {
    expect(invitationToken.safeParse('A1'.repeat(32)).success).toBe(true);
    expect(invitationToken.safeParse('A1'.repeat(31)).success).toBe(false);
    expect(invitationToken.safeParse('../'.repeat(22)).success).toBe(false);
  });
});

describe('inviteSchema', () => {
  it('accepts only the two roles', () => {
    expect(inviteSchema.safeParse({ email: 'a@example.com', role: 'Manager' }).success).toBe(true);
    expect(inviteSchema.safeParse({ email: 'a@example.com', role: 'Admin' }).success).toBe(false);
  });
});
