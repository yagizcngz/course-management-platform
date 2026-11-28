/** Percent change from `previous` to `current`; from zero, any rise counts as 100%. */
export const growthPercent = (current: number, previous: number) =>
  previous === 0 ? (current > 0 ? 100 : 0) : ((current - previous) / previous) * 100;
