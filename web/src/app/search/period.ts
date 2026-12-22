// Days such as 2024-07-31, or an empty text without a limit.
export interface Period {
  from: string;
  to: string;
}

function toDay(text: string | undefined): string {
  const time = Date.parse(`${text}T00:00:00Z`);
  // Also leaves out days that do not exist, such as February 31.
  return text && !Number.isNaN(time) && new Date(time).toISOString().slice(0, 10) === text
    ? text
    : '';
}

// Ignores a text that is not a day, and accepts the days in any order.
export function toPeriod(first: string | undefined, last: string | undefined): Period {
  const [from, to] = [toDay(first), toDay(last)];
  return from && to && from > to ? { from: to, to: from } : { from, to };
}
