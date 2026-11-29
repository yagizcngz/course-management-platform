import { useState } from "react";
import { List, Plus, Trash2 } from "lucide-react";
import { useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { useCategories } from "@/hooks/queries";
import { API_BASE } from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";
import { dynamicLabel } from "@/lib/dynamicText";
import { pillButton } from "@/lib/utils";
import { LoadFailed } from "@/components/LoadFailed";
import { Panel, field } from "./ui";

/** Admin category list with its subcategories; add and delete (the API refuses one still in use). */
export function CategoriesPanel() {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const { list: categories, isError } = useCategories();
  const [name, setName] = useState("");
  const [desc, setDesc] = useState("");
  const reload = () => queryClient.invalidateQueries({ queryKey: ["/api/categories"] });

  const add = async () => {
    if (!name.trim()) return;
    const res = await fetch(`${API_BASE}/api/categories`, {
      method: "POST",
      headers: authHeaders(),
      body: JSON.stringify({ name, description: desc }),
    }).catch(() => null);
    if (res?.ok) {
      toast.success(t("settings.categories.addSuccess"));
      setName("");
      setDesc("");
      reload();
    } else
      toast.error(
        res
          ? await readError(res, t("settings.categories.addFailed"))
          : t("settings.categories.addFailed"),
      );
  };

  const remove = async (id: number) => {
    const res = await fetch(`${API_BASE}/api/categories/${id}`, {
      method: "DELETE",
      headers: authHeaders(),
    }).catch(() => null);
    if (res?.ok) {
      toast.success(t("settings.categories.deleteSuccess"));
      reload();
    } else
      toast.error(
        res
          ? await readError(res, t("settings.categories.deleteFailed"))
          : t("settings.categories.deleteFailed"),
      );
  };

  return (
    <Panel no="01" title={t("settings.categories.title")} icon={<List />}>
      <p className="text-sm text-muted-foreground">{t("settings.categories.description")}</p>
      {isError && <LoadFailed />}
      <ul className="divide-y divide-border rounded-lg border border-border">
        {categories.map((cat) => {
          const catName = dynamicLabel("categories", cat.name);
          return (
            <li key={cat.id} className="flex min-w-0 items-start gap-4 p-4">
              <div className="min-w-0 flex-1">
                <p className="font-serif text-xl leading-tight">{catName}</p>
                <p className="mt-1 text-sm text-muted-foreground">
                  {dynamicLabel("categoryDescriptions", cat.name, cat.description ?? undefined) ||
                    t("settings.categories.noDesc")}
                </p>
                {cat.subCategories.length > 0 && (
                  <ul
                    aria-label={t("settings.categories.subCategories")}
                    className="mt-3 flex flex-wrap gap-1.5"
                  >
                    {cat.subCategories.map((s) => (
                      <li
                        key={s}
                        className="rounded-full border border-border px-2.5 py-0.5 text-xs text-foreground"
                      >
                        {dynamicLabel("subCategories", s)}
                      </li>
                    ))}
                  </ul>
                )}
              </div>
              <span className="shrink-0 font-mono text-2xs uppercase tracking-[0.14em] text-muted-foreground tabular-nums">
                {t("settings.categories.subCount", { count: cat.subCategories.length })}
              </span>
              <ConfirmDialog
                title={t("settings.categories.deleteTitle")}
                description={t("settings.categories.deleteConfirm")}
                confirmLabel={t("settings.categories.deleteBtn")}
                onConfirm={() => remove(cat.id)}
              >
                <button
                  type="button"
                  aria-label={`${t("settings.categories.deleteBtn")}: ${catName}`}
                  className="rounded-full p-2 text-destructive transition-colors hover:bg-destructive/10"
                >
                  <Trash2 className="size-4" />
                </button>
              </ConfirmDialog>
            </li>
          );
        })}
      </ul>

      <div className="space-y-4 border-t border-border pt-6">
        <h3 className="font-serif text-xl">{t("settings.categories.newCategoryTitle")}</h3>
        <div className="grid gap-3 md:grid-cols-2">
          <input
            aria-label={t("settings.categories.namePlaceholder")}
            placeholder={t("settings.categories.namePlaceholder")}
            className={field}
            value={name}
            onChange={(e) => setName(e.target.value)}
          />
          <input
            aria-label={t("settings.categories.descPlaceholder")}
            placeholder={t("settings.categories.descPlaceholder")}
            className={field}
            value={desc}
            onChange={(e) => setDesc(e.target.value)}
          />
        </div>
        <button type="button" onClick={add} className={pillButton.primary}>
          <Plus className="size-4" /> {t("settings.categories.addBtn")}
        </button>
      </div>
    </Panel>
  );
}
