import i18next from "i18next";
import { createFileRoute } from "@tanstack/react-router";
import { useTranslation } from "react-i18next";
import { PageHeader, SectionHeader } from "../components/PageHeader";
import { adminOnly } from "../hooks/useAdminGuard";
import { useReport, useSalesSummary } from "@/hooks/queries";
import { KpiCard } from "@/components/reports/KpiCard";
import { BarTrend } from "@/components/reports/BarTrend";
import { RecentStudentsTable } from "@/components/reports/RecentStudentsTable";
import { formatTry } from "@/lib/utils";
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

const growthTone = (g: number) => (g >= 0 ? "up" : "warn");

// Totals come from the API (/api/dashboard/report, /api/wallet/summary); each settles on its own, so one
// failure leaves the other's figures on screen and says what is missing.
function ReportsPage() {
  const { t } = useTranslation();
  const reportQuery = useReport();
  const salesQuery = useSalesSummary();
  const report = reportQuery.data;
  const sales = salesQuery.data;
  const isLoading = reportQuery.isPending || salesQuery.isPending;
  const shown = (v: string | number) => (isLoading ? "..." : v);

  const now = new Date();
  const currentYear = now.getFullYear();
  const studentGrowth = growthPercent(
    report?.newStudentsThisMonth ?? 0,
    report?.newStudentsLastMonth ?? 0,
  );
  const enrollmentsLast30 = report?.enrollmentsLast30Days ?? 0;
  const enrollmentGrowth = growthPercent(enrollmentsLast30, report?.enrollmentsPrevious30Days ?? 0);

  // revenue from wallet purchase records, refunds deducted
  const monthRevenue = (year: number, month: number) =>
    sales?.monthly.find((m) => m.year === year && m.month === month + 1)?.revenue ?? 0;
  const lastMonth = new Date(currentYear, now.getMonth() - 1, 1);
  const revThisMonth = monthRevenue(currentYear, now.getMonth());
  const revenueGrowth = growthPercent(
    revThisMonth,
    monthRevenue(lastMonth.getFullYear(), lastMonth.getMonth()),
  );

  // rolling 12 months ending this month (the API counts the same window); a short year marks
  // months of another year ("Oca '25")
  const trendMonths = Array.from({ length: 12 }, (_, i) => {
    const d = new Date(currentYear, now.getMonth() - 11 + i, 1);
    return { year: d.getFullYear(), month: d.getMonth() };
  });
  const monthLabel = (year: number, month: number) =>
    t(`reports.months.${month}`) + (year !== currentYear ? ` '${String(year).slice(2)}` : "");
  const enrollmentTrend = trendMonths.map(({ year, month }) => ({
    m: monthLabel(year, month),
    raw:
      report?.monthlyEnrollments.find((m) => m.year === year && m.month === month + 1)?.count ?? 0,
  }));
  const revenueTrend = trendMonths.map(({ year, month }) => ({
    m: monthLabel(year, month),
    raw: monthRevenue(year, month),
  }));

  // bottom row: the deleted count under its total, same column
  const deleted = [
    ["deletedStudents", report?.deletedStudents],
    ["deletedTeachers", report?.deletedTeachers],
    ["deletedCourses", report?.deletedCourses],
    ["deletedEnrollments", report?.deletedEnrollments],
  ] as const;

  return (
    <>
      <PageHeader crumb={t("reports.breadcrumb")} />

      <div className="p-8 space-y-8 animate-reveal">
        {(reportQuery.isError || salesQuery.isError) && (
          <p
            role="alert"
            className="rounded-md border border-destructive/40 bg-destructive/10 px-4 py-3 text-sm"
          >
            {t("common.loadFailed")}
          </p>
        )}

        <section className="space-y-4">
          <SectionHeader title={t("reports.recentlyAddedStudents")} />
          <RecentStudentsTable students={report?.recentStudents} loading={reportQuery.isPending} />
        </section>

        <div className="grid grid-cols-1 md:grid-cols-4 gap-6">
          <KpiCard
            label={t("reports.totalStudents")}
            value={shown(report?.students ?? 0)}
            hint={t("reports.vsLastMonth", { growth: studentGrowth.toFixed(1) })}
            hintTone={growthTone(studentGrowth)}
          />
          <KpiCard
            label={t("reports.totalTeachers")}
            value={shown(report?.teachers ?? 0)}
            hint={t("reports.uniqueInstructors")}
            hintTone="accent"
          />
          <KpiCard
            label={t("reports.activeCourses")}
            value={shown(report?.courses ?? 0)}
            hint={t("reports.newCoursesAdded")}
            hintTone="accent"
          />
          <KpiCard
            label={t("reports.newEnrollments")}
            value={shown(enrollmentsLast30)}
            hint={t("reports.vsPrev30Days", { growth: enrollmentGrowth.toFixed(1) })}
            hintTone={growthTone(enrollmentGrowth)}
          />
          {deleted.map(([key, count]) => (
            <KpiCard
              key={key}
              label={t(`reports.${key}`)}
              value={shown(count ?? 0)}
              hint={t(`reports.${key}Hint`)}
            />
          ))}
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 gap-6">
          <KpiCard
            label={t("reports.monthlyRevenue")}
            value={shown(formatTry(revThisMonth))}
            hint={t("reports.vsLastMonth", { growth: revenueGrowth.toFixed(1) })}
            hintTone={growthTone(revenueGrowth)}
            valueTone="accent"
          />
          <KpiCard
            label={t("reports.platformRevenue")}
            value={shown(formatTry(sales?.platformRevenue ?? 0))}
            hint={t("reports.platformRevenueHint", {
              gross: formatTry(sales?.grossRevenue ?? 0),
              teachers: formatTry(sales?.teacherEarnings ?? 0),
            })}
            valueTone="accent"
          />
        </div>

        <div className="grid grid-cols-1 md:grid-cols-3 gap-6">
          <KpiCard
            label={t("reports.sales")}
            value={shown(sales?.sales ?? 0)}
            hint={t("reports.refundsHint", { count: sales?.refunds ?? 0 })}
          />
          <KpiCard
            label={t("reports.teacherPayouts")}
            value={shown(formatTry(sales?.teacherEarnings ?? 0))}
            hint={t("reports.teacherPayoutsHint")}
          />
          <KpiCard
            label={t("reports.walletBalances")}
            value={shown(formatTry(sales?.totalBalances ?? 0))}
            hint={t("reports.walletBalancesHint")}
          />
        </div>

        {sales && sales.topCourses.length > 0 && (
          <section className="space-y-4">
            <SectionHeader title={t("reports.topCourses")} />
            <ul className="bg-card border border-border divide-y">
              {sales.topCourses.map((c) => (
                <li
                  key={c.courseId}
                  className="flex items-center justify-between px-6 py-3 text-sm"
                >
                  <span className="font-medium truncate">{c.title}</span>
                  <span className="tabular-nums text-muted-foreground">
                    {t("reports.salesCount", { count: c.sales })} · {formatTry(c.revenue)}
                  </span>
                </li>
              ))}
            </ul>
          </section>
        )}

        <section className="space-y-4">
          <SectionHeader
            title={t("reports.monthlyTrendTitle")}
            right={
              <span className="text-2xs font-mono text-muted-foreground uppercase">
                {t("reports.monthlyTrendUnit")}
              </span>
            }
          />
          <BarTrend
            data={enrollmentTrend}
            loading={isLoading}
            loadingText={t("reports.loadingChart")}
            tooltip={(n) => t("reports.enrollmentCount", { count: n })}
          />
        </section>

        <section className="space-y-4">
          <SectionHeader
            title={t("reports.revenueTrendTitle")}
            right={
              <span className="text-2xs font-mono text-muted-foreground uppercase">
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
