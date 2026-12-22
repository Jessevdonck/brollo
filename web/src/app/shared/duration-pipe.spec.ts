import { DurationPipe } from './duration-pipe';

describe('DurationPipe', () => {
  const pipe = new DurationPipe();

  it.each([
    [0, '0:00'],
    [9.9, '0:09'],
    [75, '1:15'],
    [3661, '1:01:01'],
  ])('shows %s seconds as %s', (seconds, expected) => {
    expect(pipe.transform(seconds)).toBe(expected);
  });
});
