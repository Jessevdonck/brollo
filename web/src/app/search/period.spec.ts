import { toPeriod } from './period';

describe('toPeriod', () => {
  it.each([
    ['2024-07-01', '2024-07-31', '2024-07-01', '2024-07-31'],
    ['2024-07-31', '2024-07-01', '2024-07-01', '2024-07-31'],
    ['2024-07-01', undefined, '2024-07-01', ''],
    ['abc', '2024-02-31', '', ''],
    ['2024', '2024-7-1', '', ''],
  ])('reads %s and %s', (first, last, from, to) => {
    expect(toPeriod(first, last)).toEqual({ from, to });
  });
});
