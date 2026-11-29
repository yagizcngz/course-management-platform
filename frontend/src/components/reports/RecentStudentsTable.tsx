import { useTranslation } from "react-i18next";
import type { ReportSummary } from "@/lib/api";
import { dynamicLabel } from "@/lib/dynamicText";
import { formatDate } from "@/lib/utils";

const th = "px-6 py-4 text-2xs font-mono uppercase text-muted-foreground";

/** The newest students with the courses they are in; a student without a course is inactive. */
export function RecentStudentsTable({
  students,
  loading,
}: {
  students: ReportSummary["recentStudents"] | undefined;
  loading: boolean;
}) {
  const { t, i18n } = useTranslation();
  const message = (text: string, extra = "") => (
    <tr>
      <td colSpan={4} className={`px-6 py-12 text-center text-muted-foreground text-xs ${extra}`}>
        {text}
      </td>
    </tr>
  );

  return (
    <div className="bg-card border border-border overflow-x-auto rounded-md shadow-sm">
      <table className="w-full text-left border-collapse">
        <thead>
          <tr className="bg-foreground/2 border-b border-border">
            <th className={th}>{t("reports.studentInfo")}</th>
            <th className={th}>{t("reports.enrolledCourse")}</th>
            <th className={th}>{t("reports.enrollmentDate")}</th>
            <th className={`${th} text-right`}>{t("reports.status")}</th>
          </tr>
        </thead>
        <tbody className="text-sm divide-y divide-border">
          {loading
            ? message(t("reports.loadingData"), "animate-pulse font-mono uppercase tracking-widest")
            : !students?.length
              ? message(t("reports.noRecords"))
              : students.map((s) => {
                  const fullName =
                    `${s.firstName} ${s.lastName}`.trim() || t("reports.unnamedStudent");
                  const active = s.courses.length > 0;
                  return (
                    <tr key={s.id} className="hover:bg-foreground/2 transition-colors">
                      <td className="px-6 py-4">
                        <div className="flex items-center gap-3">
                          <div
                            aria-hidden="true"
                            className="size-10 rounded bg-muted grid place-items-center text-2xs font-mono text-muted-foreground shrink-0 uppercase"
                          >
                            {fullName.slice(0, 2).toUpperCase()}
                          </div>
                          <div>
                            <div className="font-semibold">{fullName}</div>
                            <div className="text-xs text-muted-foreground">{s.email || "-"}</div>
                          </div>
                        </div>
                      </td>
                      <td className="px-6 py-4 text-muted-foreground">
                        {active ? s.courses.map((c) => dynamicLabel("courses", c)).join(", ") : "-"}
                      </td>
                      <td className="px-6 py-4 text-xs font-mono text-muted-foreground">
                        {formatDate(s.lastEnrolledAt ?? s.createdAt, i18n.language)}
                      </td>
                      <td className="px-6 py-4 text-right">
                        <span
                          className={`px-2 py-1 text-2xs font-medium rounded-sm ${
                            active ? "bg-success/10 text-success" : "bg-muted text-muted-foreground"
                          }`}
                        >
                          {active ? t("reports.active") : t("reports.inactive")}
                        </span>
                      </td>
                    </tr>
                  );
                })}
        </tbody>
      </table>
    </div>
  );
}
