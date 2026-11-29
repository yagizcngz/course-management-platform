interface KpiCardProps {
  label: string;
  value: string | number;
  hint: string;
  hintTone?: "muted" | "up" | "accent" | "warn";
  valueTone?: "default" | "accent";
}

const hintClass = {
  muted: "text-muted-foreground",
  up: "text-success",
  accent: "text-accent",
  warn: "text-foreground",
};

/** One figure with its eyebrow label and a short hint (growth, or what it counts). */
export function KpiCard({
  label,
  value,
  hint,
  hintTone = "muted",
  valueTone = "default",
}: KpiCardProps) {
  return (
    <div className="p-6 border border-border bg-card">
      <p className="text-xs font-mono text-muted-foreground uppercase mb-2">{label}</p>
      <p
        className={`text-3xl font-bold tracking-tight ${valueTone === "accent" ? "text-accent" : ""}`}
      >
        {value}
      </p>
      <p className={`mt-4 text-2xs font-medium ${hintClass[hintTone]}`}>{hint}</p>
    </div>
  );
}
