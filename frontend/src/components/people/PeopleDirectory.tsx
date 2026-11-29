import { useEffect, useState, type ReactNode } from "react";
import { useTranslation } from "react-i18next";
import { useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { Plus, Trash2 } from "lucide-react";
import { PageHeader } from "@/components/PageHeader";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { API_BASE } from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";
import { pillButton } from "@/lib/utils";
import { AddPersonModal } from "./AddPersonModal";
import { PeopleTable } from "./PeopleTable";
import { PersonProfileModal } from "./PersonProfileModal";
import { nsOf, type Branches, type Person, type PersonKind } from "./types";

/** The admin directory of one kind of person: search, bulk delete, profile and add dialogs. */
export function PeopleDirectory({
  kind,
  rows,
  isLoading,
  isError,
  search,
  onSearch,
  footer,
  branches,
}: {
  kind: PersonKind;
  rows: Person[];
  isLoading: boolean;
  isError: boolean;
  search: string;
  onSearch: (value: string) => void;
  /** Under the table; `clearSelection` lets a pager drop rows that are no longer shown. */
  footer: (clearSelection: () => void) => ReactNode;
  /** Teacher-only: enables the branch column and pickers. */
  branches?: Branches;
}) {
  const { t } = useTranslation();
  const ns = nsOf(kind);
  const queryClient = useQueryClient();
  const [editMode, setEditMode] = useState(false);
  const [selected, setSelected] = useState<number[]>([]);
  const [profile, setProfile] = useState<Person | null>(null);
  const [adding, setAdding] = useState(false);

  useEffect(() => {
    if (isError) toast.error(t("common.loadFailed"));
  }, [isError, t]);

  const reload = () => queryClient.invalidateQueries({ queryKey: [`/api/${ns}`] });

  const confirmDelete = async () => {
    if (selected.length === 0) return;
    try {
      const res = await fetch(`${API_BASE}/api/${ns}/bulk-delete`, {
        method: "POST",
        headers: authHeaders(),
        body: JSON.stringify(selected),
      });
      if (res.ok) {
        toast.success(t(`${ns}.errors.deleteSuccess`, { count: selected.length }));
        setSelected([]);
        setEditMode(false);
      } else {
        toast.error(await readError(res, t(`${ns}.errors.deleteFailed`)));
      }
    } catch {
      toast.error(t(`${ns}.errors.deleteFailed`));
    }
    // the API deletes all or none; reload either way so the table matches the database
    void reload();
  };

  return (
    <>
      <PageHeader
        crumb={t(`${ns}.breadcrumb`)}
        searchValue={search}
        onSearchChange={(v) => {
          // a hidden row must never stay selected for bulk delete
          onSearch(v);
          setSelected([]);
        }}
        action={
          <div className="flex gap-2">
            {editMode && selected.length > 0 && (
              <ConfirmDialog
                title={t(`${ns}.deleteConfirmTitle`)}
                description={
                  <>
                    {t(`${ns}.deleteConfirmText1`)} <strong>{selected.length}</strong>{" "}
                    {t(`${ns}.deleteConfirmText2`)} {t(`${ns}.deleteConfirmWarning`)}
                  </>
                }
                confirmLabel={t(kind === "student" ? "students.yes" : "teachers.yesDelete")}
                onConfirm={confirmDelete}
              >
                <button className={pillButton.danger}>
                  <Trash2 className="size-4" />
                  {t(`${ns}.deleteSelected`, { count: selected.length })}
                </button>
              </ConfirmDialog>
            )}

            <button
              onClick={() => {
                setEditMode(!editMode);
                setSelected([]);
              }}
              className={pillButton.outline}
            >
              {editMode
                ? t(`${ns}.cancel`)
                : t(kind === "student" ? "students.editStudents" : "teachers.editTeachers")}
            </button>

            <button onClick={() => setAdding(true)} className={pillButton.primary}>
              <Plus className="size-4" />
              {t(kind === "student" ? "students.newStudent" : "teachers.newTeacher")}
            </button>
          </div>
        }
      />

      <div className="p-8 animate-reveal">
        <div className="flex items-end justify-between border-b border-foreground/10 pb-2 mb-4">
          <h2 className="text-sm font-bold uppercase tracking-widest">
            {t(kind === "student" ? "students.allStudents" : "teachers.allTeachers")}
          </h2>
        </div>

        <PeopleTable
          kind={kind}
          rows={rows}
          isLoading={isLoading}
          isError={isError}
          selectable={editMode}
          selected={selected}
          onToggle={(id) =>
            setSelected((prev) =>
              prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id],
            )
          }
          onToggleAll={(checked) => setSelected(checked ? rows.map((r) => r.id) : [])}
          onOpen={setProfile}
        />

        <div className="flex items-center justify-between mt-4 text-xs text-muted-foreground font-mono">
          {footer(() => setSelected([]))}
        </div>
      </div>

      {profile && (
        <PersonProfileModal
          key={profile.id}
          kind={kind}
          person={profile}
          branches={branches}
          onClose={() => setProfile(null)}
          onSaved={(updated) => {
            setProfile(updated);
            void reload();
          }}
        />
      )}

      {adding && (
        <AddPersonModal
          kind={kind}
          branches={branches}
          onClose={() => setAdding(false)}
          onCreated={() => {
            setAdding(false);
            void reload();
          }}
        />
      )}
    </>
  );
}
