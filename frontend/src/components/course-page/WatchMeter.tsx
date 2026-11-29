import { useTranslation } from "react-i18next";
import { REQUIRED_SHARE } from "@/lib/watchProgress";

/** Live share of the video really watched, with the completion mark drawn on the track. */
export function WatchMeter({ share }: { share: number }) {
  const { t } = useTranslation();
  const pct = Math.round(share * 100);
  const need = REQUIRED_SHARE * 100;
  const ready = share >= REQUIRED_SHARE;
  return (
    <div className="mt-3 rounded-xl border border-border bg-card px-4 py-3">
      <div className="flex flex-wrap items-baseline justify-between gap-2 font-mono text-2xs uppercase tracking-[0.14em] text-muted-foreground">
        <span>{t("lessons.watched", { percent: pct })}</span>
        <span className={ready ? "text-gold" : undefined}>
          {ready ? t("lessons.watchReady") : t("lessons.watchNeed", { percent: need })}
        </span>
      </div>
      <div
        role="progressbar"
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={pct}
        aria-label={t("lessons.watched", { percent: pct })}
        className="relative mt-2 h-1.5 rounded-full bg-muted"
      >
        <div
          className="h-full rounded-full bg-gold transition-[width] duration-500"
          style={{ width: `${pct}%` }}
        />
        <span
          aria-hidden="true"
          className="absolute -top-1 h-3.5 w-px bg-foreground/60"
          style={{ left: `${need}%` }}
        />
      </div>
    </div>
  );
}
