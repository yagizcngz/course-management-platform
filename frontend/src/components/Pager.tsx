import { useTranslation } from "react-i18next";
import { ChevronLeft, ChevronRight } from "lucide-react";

/** Previous / next under a paged list, with "page x of y"; nothing when everything fits on one page. */
export function Pager({
  page,
  pageSize,
  total,
  onPage,
}: {
  page: number;
  pageSize: number;
  total: number;
  onPage: (page: number) => void;
}) {
  const { t } = useTranslation();
  const pages = Math.max(1, Math.ceil(total / pageSize));
  if (pages === 1) return null;
  const button =
    "inline-flex items-center gap-1 rounded-md border border-border px-3 py-1.5 text-xs disabled:opacity-40";
  return (
    <nav aria-label={t("pager.label")} className="flex items-center justify-end gap-3 text-xs">
      <button
        type="button"
        className={button}
        disabled={page <= 1}
        onClick={() => onPage(page - 1)}
      >
        <ChevronLeft className="size-3.5" aria-hidden />
        {t("pager.prev")}
      </button>
      <span className="font-mono tabular-nums text-muted-foreground">
        {t("pager.status", { page, pages })}
      </span>
      <button
        type="button"
        className={button}
        disabled={page >= pages}
        onClick={() => onPage(page + 1)}
      >
        {t("pager.next")}
        <ChevronRight className="size-3.5" aria-hidden />
      </button>
    </nav>
  );
}
