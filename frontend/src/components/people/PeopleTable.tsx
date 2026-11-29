import { useTranslation } from "react-i18next";
import { dynamicLabel } from "@/lib/dynamicText";
import { formatDate, initialsOf } from "@/lib/utils";
import { fullNameOf, isActive, isTeacher, nsOf, type Person, type PersonKind } from "./types";

const th = "px-6 py-4 text-2xs font-mono uppercase text-muted-foreground";
const checkbox =
  "size-4 rounded border-border text-foreground focus:ring-foreground cursor-pointer";

/** Directory table; rows are selectable in edit mode, and the name opens the profile. */
export function PeopleTable({
  kind,
  rows,
  isLoading,
  isError,
  selectable,
  selected,
  onToggle,
  onToggleAll,
  onOpen,
}: {
  kind: PersonKind;
  rows: Person[];
  isLoading: boolean;
  isError: boolean;
  selectable: boolean;
  selected: number[];
  onToggle: (id: number) => void;
  onToggleAll: (checked: boolean) => void;
  onOpen: (person: Person) => void;
}) {
  const { t, i18n } = useTranslation();
  const ns = nsOf(kind);
  const withBranch = kind === "teacher";
  const columns = (withBranch ? 5 : 4) + (selectable ? 1 : 0);
  const message = (text: string, pulse = false) => (
    <tr>
      <td
        colSpan={columns}
        className={`px-6 py-12 text-center text-muted-foreground ${
          pulse ? "animate-pulse font-mono text-xs uppercase tracking-widest" : "text-xs"
        }`}
      >
        {text}
      </td>
    </tr>
  );

  return (
    <div className="bg-card border border-border overflow-x-auto rounded-md shadow-sm">
      <table className="w-full text-left border-collapse">
        <thead>
          <tr className="bg-foreground/2 border-b border-border">
            <th className={th}>{t(`${ns}.${kind}`)}</th>
            <th className={th}>{t(`${ns}.email`)}</th>
            {withBranch && <th className={th}>{t("teachers.branch")}</th>}
            <th className={`${th} ${withBranch ? "text-right" : ""}`}>
              {t(`${ns}.registrationDate`)}
            </th>
            <th className={`${th} text-right`}>{t(`${ns}.status`)}</th>
            {selectable && (
              <th className={`${th} text-right`}>
                <input
                  type="checkbox"
                  aria-label={t("common.selectAllRows")}
                  className={checkbox}
                  onChange={(e) => onToggleAll(e.target.checked)}
                  checked={rows.length > 0 && selected.length === rows.length}
                />
              </th>
            )}
          </tr>
        </thead>
        <tbody className="text-sm divide-y divide-border">
          {isLoading
            ? message(t(`${ns}.loading`), true)
            : isError
              ? message(t("common.loadFailed"))
              : rows.length === 0
                ? message(t(`${ns}.notFound`))
                : rows.map((p) => {
                    const name =
                      fullNameOf(p) ||
                      t(kind === "student" ? "students.unnamedStudent" : "teachers.unnamedTeacher");
                    const active = isActive(p);
                    return (
                      <tr
                        key={p.id}
                        className={`hover:bg-foreground/2 transition-colors ${
                          selected.includes(p.id) ? "bg-foreground/5" : ""
                        }`}
                      >
                        <td className="px-6 py-4">
                          <button
                            type="button"
                            onClick={() => onOpen(p)}
                            title={t(`${ns}.viewProfile`)}
                            className="flex items-center gap-3 cursor-pointer group w-fit text-left"
                          >
                            <span className="size-10 rounded bg-muted grid place-items-center text-2xs font-mono text-muted-foreground shrink-0 uppercase group-hover:bg-foreground group-hover:text-background transition-colors duration-300">
                              {initialsOf(name)}
                            </span>
                            <span>
                              <span className="block font-semibold group-hover:underline">
                                {name}
                              </span>
                              <span className="block text-xs text-muted-foreground font-mono">
                                {isTeacher(p) ? p.teacherNumber || p.id : p.studentNumber || "-"}
                              </span>
                            </span>
                          </button>
                        </td>
                        <td className="px-6 py-4 text-muted-foreground">{p.email || "-"}</td>
                        {isTeacher(p) && (
                          <td className="px-6 py-4 text-muted-foreground">
                            {p.branch ? dynamicLabel("categories", p.branch) : "-"}
                          </td>
                        )}
                        <td
                          className={`px-6 py-4 text-xs font-mono text-muted-foreground ${
                            withBranch ? "text-right" : ""
                          }`}
                        >
                          {formatDate(p.createdAt, i18n.language)}
                        </td>
                        <td className="px-6 py-4 text-right">
                          <span
                            className={`px-2 py-1 text-2xs font-medium rounded-sm ${
                              active
                                ? "bg-success/10 text-success"
                                : "bg-muted text-muted-foreground"
                            }`}
                          >
                            {t(active ? `${ns}.active` : `${ns}.inactive`)}
                          </span>
                        </td>
                        {selectable && (
                          <td className="px-6 py-4 text-right">
                            <input
                              type="checkbox"
                              aria-label={t("common.selectRow", { name })}
                              className={checkbox}
                              checked={selected.includes(p.id)}
                              onChange={() => onToggle(p.id)}
                            />
                          </td>
                        )}
                      </tr>
                    );
                  })}
        </tbody>
      </table>
    </div>
  );
}
