import { useId, type ReactNode } from "react";
import { useTranslation } from "react-i18next";
import { Switch } from "@/components/ui/switch";

export const field =
  "h-10 w-full min-w-0 rounded-lg border border-border bg-background px-3 text-sm outline-none transition-[border-color,box-shadow] focus:border-gold focus:ring-4 focus:ring-gold/15";

/** A numbered settings card with a serif title. */
export function Panel({
  no,
  title,
  icon,
  children,
}: {
  no: string;
  title: string;
  icon: ReactNode;
  children: ReactNode;
}) {
  return (
    <section className="min-w-0 space-y-5 rounded-xl border border-border bg-card p-6">
      <div className="flex items-start justify-between gap-4">
        <div className="min-w-0">
          <p className="font-mono text-2xs uppercase tracking-[0.16em] text-muted-foreground">
            {no}
          </p>
          <h2 className="mt-1 font-serif text-2xl leading-tight">{title}</h2>
        </div>
        <span className="text-gold [&>svg]:size-5" aria-hidden="true">
          {icon}
        </span>
      </div>
      {children}
    </section>
  );
}

/** A labelled switch that saves at once. */
export function SwitchRow({
  label,
  checked,
  onChange,
}: {
  label: string;
  checked: boolean;
  onChange: (v: boolean) => void;
}) {
  const id = useId();
  return (
    <div className="flex items-center justify-between gap-4 rounded-lg border border-border p-4">
      <label htmlFor={id} className="text-sm font-medium">
        {label}
      </label>
      <Switch id={id} checked={checked} onCheckedChange={onChange} />
    </div>
  );
}

/** A list that failed to load says so instead of looking empty. */
export const LoadFailed = () => {
  const { t } = useTranslation();
  return (
    <p role="alert" className="text-sm text-destructive">
      {t("common.loadFailed")}
    </p>
  );
};
