/** Twelve monthly bars scaled to the largest month, with the exact value on hover. */
export function BarTrend({
  data,
  loading,
  loadingText,
  tooltip,
}: {
  data: { m: string; raw: number }[];
  loading: boolean;
  loadingText: string;
  tooltip: (raw: number) => string;
}) {
  const max = Math.max(...data.map((d) => d.raw), 1);
  return (
    <div className="bg-card border border-border p-6 relative">
      {loading && (
        <div className="absolute inset-0 z-10 bg-background/50 backdrop-blur-sm flex items-center justify-center font-mono text-xs animate-pulse">
          {loadingText}
        </div>
      )}
      <div className="flex items-end gap-2 h-64">
        {data.map((d) => (
          <div key={d.m} className="flex-1 min-w-0 flex flex-col items-center gap-2 group">
            <div className="w-full flex items-end h-full relative">
              <div className="absolute -top-8 left-1/2 -translate-x-1/2 bg-foreground text-background text-2xs font-medium py-1 px-2 rounded opacity-0 group-hover:opacity-100 transition-opacity pointer-events-none whitespace-nowrap">
                {tooltip(d.raw)}
              </div>
              <div
                className="w-full bg-accent/80 hover:bg-accent transition-[height,background-color] duration-500 rounded-t-sm"
                style={{ height: `${(d.raw / max) * 200}px` }}
              />
            </div>
            <span className="text-2xs font-mono text-muted-foreground uppercase truncate max-w-full">
              {d.m}
            </span>
          </div>
        ))}
      </div>
    </div>
  );
}
