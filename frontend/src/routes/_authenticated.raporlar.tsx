import i18next from "i18next";
import { createFileRoute } from "@tanstack/react-router";
import { PageHeader, SectionHeader } from "../components/PageHeader";
import { useState, useEffect } from "react";
import { useTranslation } from "react-i18next";
import { adminOnly } from "../hooks/useAdminGuard";

import { API_BASE } from "@/components/courseHelpers";
import { authHeaders } from "@/lib/auth";
import { toast } from "sonner";
import { formatTry, formatDate } from "@/lib/utils";
import { growthPercent } from "@/lib/growth";
export const Route = createFileRoute("/_authenticated/raporlar")({
  head: () => ({
    meta: [
      { title: i18next.t("pageTitles.reports") },
      { name: "description", content: "Platformun performans ve gelir raporları." },
    ],
  }),
  component: adminOnly(ReportsPage),
});

interface SalesSummary {
  sales: number;
  refunds: number;
  grossRevenue: number;
  teacherEarnings: number;
  platformRevenue: number;
  totalBalances: number;
  monthly: { year: number; month: number; revenue: number; sales: number; refunds: number }[];
  topCourses: { courseId: number; title: string; revenue: number; sales: number }[];
}

interface ReportSummary {
  students: number;
  teachers: number;
  courses: number;
  deletedStudents: number;
  deletedTeachers: number;
  deletedCourses: number;
  deletedEnrollments: number;
  newStudentsThisMonth: number;
  newStudentsLastMonth: number;
  enrollmentsLast30Days: number;
  enrollmentsPrevious30Days: number;
  monthlyEnrollments: { year: number; month: number; count: number }[];
  recentStudents: {
    id: number;
    firstName: string;
    lastName: string;
    email: string;
    createdAt: string;
    courses: string[];
    lastEnrolledAt: string | null;
  }[];
}

interface KpiCardProps {
  label: string;
  value: string | number;
  hint: string;
  hintTone?: "muted" | "up" | "accent" | "warn";
  valueTone?: "default" | "accent";
}

function KpiCard({ label, value, hint, hintTone = "muted", valueTone = "default" }: KpiCardProps) {
  const toneClass =
    hintTone === "up"
      ? "text-success"
      : hintTone === "accent"
        ? "text-accent"
        : hintTone === "warn"
          ? "text-foreground"
          : "text-muted-foreground";
  const valueClass =
    valueTone === "accent"
      ? "text-3xl font-bold tracking-tight text-accent"
      : "text-3xl font-bold tracking-tight";
  return (
    <div className="p-6 border border-border bg-card">
      <p className="text-xs font-mono text-muted-foreground uppercase mb-2">{label}</p>
      <h3 className={valueClass}>{value}</h3>
      <div className={`mt-4 text-[10px] font-bold ${toneClass}`}>{hint}</div>
    </div>
  );
}

function ReportsPage() {
  const { t, i18n } = useTranslation();
  const [report, setReport] = useState<ReportSummary | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [sales, setSales] = useState<SalesSummary | null>(null);

  // Totals come from the API (GET /api/dashboard/report); the page no longer downloads the full lists
  useEffect(() => {
    const fetchReportsData = async () => {
      const headers = authHeaders();
      // each request settles on its own: one failure must not blank the whole report
      const get = (path: string) => fetch(`${API_BASE}${path}`, { headers }).catch(() => null);
      const json = async <T,>(res: Response | null, set: (v: T) => void) => {
        if (res?.ok) set(await res.json());
        return !!res?.ok;
      };

      try {
        const [reportRes, salesRes] = await Promise.all([
          // months are counted in the viewer's time zone, like the chart labels
          get(
            `/api/dashboard/report?tz=${encodeURIComponent(Intl.DateTimeFormat().resolvedOptions().timeZone)}`,
          ),
          get("/api/wallet/summary"),
        ]);
        const ok = await Promise.all([json(reportRes, setReport), json(salesRes, setSales)]);
        if (ok.includes(false)) toast.error(t("common.loadFailed"));
      } catch {
        toast.error(t("common.loadFailed"));
      } finally {
        setIsLoading(false);
      }
    };
    fetchReportsData();
    // eslint-disable-next-line react-hooks/exhaustive-deps -- load once; t only words the failure toast
  }, []);

  const now = new Date();
  const currentMonth = now.getMonth();
  const currentYear = now.getFullYear();

  const studentGrowth = growthPercent(
    report?.newStudentsThisMonth ?? 0,
    report?.newStudentsLastMonth ?? 0,
  );
  const enrollmentsLast30 = report?.enrollmentsLast30Days ?? 0;
  const enrollmentGrowth = growthPercent(enrollmentsLast30, report?.enrollmentsPrevious30Days ?? 0);

  // Revenue: from wallet purchase records (refunds deducted, net) — /api/wallet/summary
  const monthRevenue = (year: number, month: number) =>
    sales?.monthly.find((m) => m.year === year && m.month === month + 1)?.revenue ?? 0;
  const lastMonthDate = new Date(currentYear, currentMonth - 1, 1);
  const revThisMonth = monthRevenue(currentYear, currentMonth);
  const revLastMonth = monthRevenue(lastMonthDate.getFullYear(), lastMonthDate.getMonth());
  const revenueGrowth = growthPercent(revThisMonth, revLastMonth);

  const dynamicRevenue = formatTry(revThisMonth);

  const totalStudents = report?.students ?? 0;
  const activeCourses = report?.courses ?? 0;
  const totalTeachers = report?.teachers ?? 0;
  const totalDeletedStudents = report?.deletedStudents ?? 0;
  const totalDeletedCourses = report?.deletedCourses ?? 0;
  const totalDeletedTeachers = report?.deletedTeachers ?? 0;
  const totalDeletedEnrollments = report?.deletedEnrollments ?? 0;

  // Rolling 12 months ending this month (the API counts the same window)
  const trendMonths = Array.from({ length: 12 }).map((_, i) => {
    const d = new Date(currentYear, currentMonth - 11 + i, 1);
    return { year: d.getFullYear(), month: d.getMonth() };
  });

  const monthCounts = trendMonths.map(
    ({ year, month }) =>
      report?.monthlyEnrollments.find((m) => m.year === year && m.month === month + 1)?.count ?? 0,
  );

  // Short year is added to avoid confusion for months falling in a different year (e.g. "Oca '25")
  const monthLabel = (year: number, month: number) =>
    t(`reports.months.${month}`) + (year !== currentYear ? ` '${String(year).slice(2)}` : "");
  const dynamicMonthlyTrend = trendMonths.map(({ year, month }, index) => ({
    m: monthLabel(year, month),
    raw: monthCounts[index],
  }));
  const revenueTrend = trendMonths.map(({ year, month }) => ({
    m: monthLabel(year, month),
    raw: monthRevenue(year, month),
  }));

  return (
    <>
      <PageHeader crumb={t("reports.breadcrumb")} />

      <div className="p-8 space-y-8 animate-reveal">
        {/* Recently Added Students — at the top */}
        <section className="space-y-4">
          <SectionHeader title={t("reports.recentlyAddedStudents")} />
          <div className="bg-card border border-border overflow-x-auto rounded-md shadow-sm">
            <table className="w-full text-left border-collapse">
              <thead>
                <tr className="bg-foreground/2 border-b border-border">
                  <th className="px-6 py-4 text-[10px] font-mono uppercase text-muted-foreground">
                    {t("reports.studentInfo")}
                  </th>
                  <th className="px-6 py-4 text-[10px] font-mono uppercase text-muted-foreground">
                    {t("reports.enrolledCourse")}
                  </th>
                  <th className="px-6 py-4 text-[10px] font-mono uppercase text-muted-foreground">
                    {t("reports.enrollmentDate")}
                  </th>
                  <th className="px-6 py-4 text-[10px] font-mono uppercase text-muted-foreground text-right">
                    {t("reports.status")}
                  </th>
                </tr>
              </thead>
              <tbody className="text-sm divide-y divide-border">
                {isLoading ? (
                  <tr>
                    <td
                      colSpan={4}
                      className="px-6 py-12 text-center text-muted-foreground animate-pulse font-mono text-xs uppercase tracking-widest"
                    >
                      {t("reports.loadingData")}
                    </td>
                  </tr>
                ) : !report || report.recentStudents.length === 0 ? (
                  <tr>
                    <td
                      colSpan={4}
                      className="px-6 py-12 text-center text-muted-foreground text-xs"
                    >
                      {t("reports.noRecords")}
                    </td>
                  </tr>
                ) : (
                  report.recentStudents.map((s) => {
                    const fullName =
                      `${s.firstName} ${s.lastName}`.trim() || t("reports.unnamedStudent");
                    const initials = fullName.slice(0, 2).toUpperCase();
                    const active = s.courses.length > 0;
                    const course = active
                      ? s.courses
                          .map((title) =>
                            i18n.exists(`dynamic.courses.${title}`)
                              ? t(`dynamic.courses.${title}`)
                              : title,
                          )
                          .join(", ")
                      : "-";
                    const date = formatDate(s.lastEnrolledAt ?? s.createdAt, i18n.language);

                    return (
                      <tr key={s.id} className="hover:bg-foreground/2 transition-colors">
                        <td className="px-6 py-4">
                          <div className="flex items-center gap-3">
                            <div className="size-10 rounded bg-muted grid place-items-center text-[10px] font-mono text-muted-foreground shrink-0 uppercase">
                              {initials}
                            </div>
                            <div>
                              <div className="font-semibold">{fullName}</div>
                              <div className="text-xs text-muted-foreground">{s.email || "-"}</div>
                            </div>
                          </div>
                        </td>
                        <td className="px-6 py-4 text-muted-foreground">{course}</td>
                        <td className="px-6 py-4 text-xs font-mono text-muted-foreground">
                          {date}
                        </td>
                        <td className="px-6 py-4 text-right">
                          <span
                            className={`px-2 py-1 text-[10px] font-bold rounded-sm ${
                              active
                                ? "bg-success/10 text-success"
                                : "bg-muted text-muted-foreground"
                            }`}
                          >
                            {active ? t("reports.active") : t("reports.inactive")}
                          </span>
                        </td>
                      </tr>
                    );
                  })
                )}
              </tbody>
            </table>
          </div>
        </section>

        {/* KPI cards — top row: totals, bottom row: related "silinen" card in the same column */}
        <div className="grid grid-cols-1 md:grid-cols-4 gap-6">
          <KpiCard
            label={t("reports.totalStudents")}
            value={isLoading ? "..." : totalStudents}
            hint={t("reports.vsLastMonth", { growth: studentGrowth.toFixed(1) })}
            hintTone={studentGrowth >= 0 ? "up" : "warn"}
          />
          <KpiCard
            label={t("reports.totalTeachers")}
            value={isLoading ? "..." : totalTeachers}
            hint={t("reports.uniqueInstructors")}
            hintTone="accent"
          />
          <KpiCard
            label={t("reports.activeCourses")}
            value={isLoading ? "..." : activeCourses}
            hint={t("reports.newCoursesAdded")}
            hintTone="accent"
          />
          <KpiCard
            label={t("reports.newEnrollments")}
            value={isLoading ? "..." : enrollmentsLast30}
            hint={t("reports.vsPrev30Days", { growth: enrollmentGrowth.toFixed(1) })}
            hintTone={enrollmentGrowth >= 0 ? "up" : "warn"}
          />
          <KpiCard
            label={t("reports.deletedStudents")}
            value={isLoading ? "..." : totalDeletedStudents}
            hint={t("reports.deletedStudentsHint")}
            hintTone="muted"
          />
          <KpiCard
            label={t("reports.deletedTeachers")}
            value={isLoading ? "..." : totalDeletedTeachers}
            hint={t("reports.deletedTeachersHint")}
            hintTone="muted"
          />
          <KpiCard
            label={t("reports.deletedCourses")}
            value={isLoading ? "..." : totalDeletedCourses}
            hint={t("reports.deletedCoursesHint")}
            hintTone="muted"
          />
          <KpiCard
            label={t("reports.deletedEnrollments")}
            value={isLoading ? "..." : totalDeletedEnrollments}
            hint={t("reports.deletedEnrollmentsHint")}
            hintTone="muted"
          />
        </div>

        {/* Monthly Revenue and Annual Revenue (Projection) — side by side */}
        <div className="grid grid-cols-1 md:grid-cols-2 gap-6">
          <KpiCard
            label={t("reports.monthlyRevenue")}
            value={isLoading ? "..." : dynamicRevenue}
            hint={t("reports.vsLastMonth", { growth: revenueGrowth.toFixed(1) })}
            hintTone={revenueGrowth >= 0 ? "up" : "warn"}
            valueTone="accent"
          />
          <KpiCard
            label={t("reports.platformRevenue")}
            value={isLoading ? "..." : formatTry(sales?.platformRevenue ?? 0)}
            hint={t("reports.platformRevenueHint", {
              gross: formatTry(sales?.grossRevenue ?? 0),
              teachers: formatTry(sales?.teacherEarnings ?? 0),
            })}
            hintTone="muted"
            valueTone="accent"
          />
        </div>

        <div className="grid grid-cols-1 md:grid-cols-3 gap-6">
          <KpiCard
            label={t("reports.sales")}
            value={isLoading ? "..." : (sales?.sales ?? 0)}
            hint={t("reports.refundsHint", { count: sales?.refunds ?? 0 })}
            hintTone="muted"
          />
          <KpiCard
            label={t("reports.teacherPayouts")}
            value={isLoading ? "..." : formatTry(sales?.teacherEarnings ?? 0)}
            hint={t("reports.teacherPayoutsHint")}
            hintTone="muted"
          />
          <KpiCard
            label={t("reports.walletBalances")}
            value={isLoading ? "..." : formatTry(sales?.totalBalances ?? 0)}
            hint={t("reports.walletBalancesHint")}
            hintTone="muted"
          />
        </div>

        {sales && sales.topCourses.length > 0 && (
          <section className="space-y-4">
            <SectionHeader title={t("reports.topCourses")} />
            <div className="bg-card border border-border divide-y">
              {sales.topCourses.map((c) => (
                <div
                  key={c.courseId}
                  className="flex items-center justify-between px-6 py-3 text-sm"
                >
                  <span className="font-medium truncate">{c.title}</span>
                  <span className="tabular-nums text-muted-foreground">
                    {t("reports.salesCount", { count: c.sales })} · {formatTry(c.revenue)}
                  </span>
                </div>
              ))}
            </div>
          </section>
        )}

        <section className="space-y-4">
          <SectionHeader
            title={t("reports.monthlyTrendTitle")}
            right={
              <span className="text-[10px] font-mono text-muted-foreground uppercase">
                {t("reports.monthlyTrendUnit")}
              </span>
            }
          />
          <BarTrend
            data={dynamicMonthlyTrend}
            loading={isLoading}
            loadingText={t("reports.loadingChart")}
            tooltip={(n) => t("reports.enrollmentCount", { count: n })}
          />
        </section>

        <section className="space-y-4">
          <SectionHeader
            title={t("reports.revenueTrendTitle")}
            right={
              <span className="text-[10px] font-mono text-muted-foreground uppercase">
                {t("reports.revenueTrendUnit")}
              </span>
            }
          />
          <BarTrend
            data={revenueTrend}
            loading={isLoading}
            loadingText={t("reports.loadingChart")}
            tooltip={(n) => formatTry(n)}
          />
        </section>
      </div>
    </>
  );
}

/** Twelve monthly bars scaled to the largest month, with the exact value on hover. */
function BarTrend({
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
        <div className="absolute inset-0 z-10 bg-background/50 backdrop-blur-sm flex items-center justify-center font-mono text-xs font-bold animate-pulse">
          {loadingText}
        </div>
      )}
      <div className="flex items-end gap-2 h-64">
        {data.map((d) => (
          <div key={d.m} className="flex-1 min-w-0 flex flex-col items-center gap-2 group">
            <div className="w-full flex items-end h-full relative">
              <div className="absolute -top-8 left-1/2 -translate-x-1/2 bg-foreground text-background text-[10px] font-bold py-1 px-2 rounded opacity-0 group-hover:opacity-100 transition-opacity pointer-events-none whitespace-nowrap">
                {tooltip(d.raw)}
              </div>
              <div
                className="w-full bg-accent/80 hover:bg-accent transition-all duration-500 rounded-t-sm"
                style={{ height: `${(d.raw / max) * 200}px` }}
              />
            </div>
            <span className="text-[10px] font-mono text-muted-foreground uppercase truncate max-w-full">
              {d.m}
            </span>
          </div>
        ))}
      </div>
    </div>
  );
}
