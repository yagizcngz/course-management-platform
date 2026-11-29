import { useId } from "react";
import { SlidersHorizontal, X } from "lucide-react";
import { useTranslation } from "react-i18next";
import { SORTS, type CourseSearch } from "@/lib/courseFilters";
import { chip } from "@/lib/utils";

/** The bar over the catalogue grid: filter toggle (small screens), sort, clear filters, result count. */
export function CatalogToolbar({
  filtersOpen,
  onToggleFilters,
  refinements,
  sort,
  searching,
  onSort,
  onClear,
  status,
}: {
  filtersOpen: boolean;
  onToggleFilters: () => void;
  /** How many filters are set. */
  refinements: number;
  sort: CourseSearch["sort"];
  /** A search term is typed: "relevance" becomes the default sort. */
  searching: boolean;
  onSort: (sort: CourseSearch["sort"]) => void;
  onClear: () => void;
  status: string;
}) {
  const { t } = useTranslation();
  const sortId = useId();
  return (
    <div className="mt-3 mb-6 flex flex-wrap items-center justify-between gap-3 border-y border-border py-3">
      <div className="flex flex-wrap items-center gap-3">
        <button
          type="button"
          aria-expanded={filtersOpen}
          aria-controls="catalog-filters"
          onClick={onToggleFilters}
          className={`${chip(filtersOpen || refinements > 0)} lg:hidden`}
        >
          <SlidersHorizontal className="size-3.5" aria-hidden="true" />
          {t("catalog.facets.title")}
          {refinements > 0 && <span className="font-mono">{refinements}</span>}
        </button>
        <div className="flex items-center gap-2 text-sm text-muted-foreground">
          <label htmlFor={sortId}>{t("catalog.sort")}</label>
          <select
            id={sortId}
            value={sort ?? (searching ? "" : "popular")}
            onChange={(e) => onSort(SORTS.find((s) => s === e.target.value))}
            className="h-8 rounded-md border border-border bg-card px-2 text-sm text-foreground outline-none focus:border-foreground"
          >
            {searching && <option value="">{t("catalog.sorts.relevance")}</option>}
            {SORTS.map((s) => (
              <option key={s} value={s}>
                {t(`catalog.sorts.${s}`)}
              </option>
            ))}
          </select>
        </div>
        {refinements > 0 && (
          <button
            type="button"
            onClick={onClear}
            className="inline-flex items-center gap-1 text-sm text-muted-foreground underline underline-offset-4 hover:text-foreground"
          >
            <X className="size-3.5" aria-hidden="true" />
            {t("catalog.clearFilters")}
          </button>
        )}
      </div>
      <p role="status" aria-live="polite" className="font-mono text-xs text-muted-foreground">
        {status}
      </p>
    </div>
  );
}
