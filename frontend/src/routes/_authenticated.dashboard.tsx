import i18next from "i18next";
import { useState } from "react";
import { createFileRoute, Link } from "@tanstack/react-router";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { BadgeStrip, useBadges } from "@/components/Badges";
import { CourseDetailModal } from "@/components/CourseDetailModal";
import { CourseGrid } from "@/components/CourseGrid";
import { CourseStatusPill } from "@/components/CourseProgressBar";
import { LoadFailed } from "@/components/LoadFailed";
import { PageHeader, SectionHeader } from "@/components/PageHeader";
import { getJson, useCategories, useCourses, useTeachers } from "@/hooks/queries";
import { useCourseStats } from "@/hooks/useCourseStats";
import { joinCourse, leaveCourse, useMyCourses } from "@/hooks/useMyCourses";
import type { Course } from "@/lib/api";
import { getRoleFromToken, isAdminRole, isTeacherRole } from "@/lib/auth";
import { dynamicLabel } from "@/lib/dynamicText";

export const Route = createFileRoute("/_authenticated/dashboard")({
  head: () => ({
    meta: [
      { title: i18next.t("pageTitles.dashboard") },
      { name: "description", content: i18next.t("pageDescriptions.dashboard") },
    ],
  }),
  component: HomePage,
});

const gridColumns = "md:grid-cols-2 lg:grid-cols-3";
const box = "py-8 text-center text-muted-foreground text-xs border border-border bg-card";

function HomePage() {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const badges = useBadges();
  const role = getRoleFromToken();
  const isAdmin = isAdminRole(role);
  // students see their own standing on each card; teachers and admins see the plain catalogue
  const isStudent = !isAdmin && !isTeacherRole(role);
  const courses = useCourses();
  const teachers = useTeachers().data ?? [];
  const { names: categories } = useCategories();
  // participant-only endpoint; admins see no recommendations
  const recommended = useQuery({
    queryKey: ["/api/courses/recommended"],
    queryFn: () => getJson<Course[]>("/api/courses/recommended"),
    enabled: !isAdmin,
  });
  const { byId: stats } = useCourseStats();
  const studentsOf = (c: Course) => stats.get(c.id)?.students ?? 0;
  const { relation } = useMyCourses();
  const [showAll, setShowAll] = useState(false);
  const [selected, setSelected] = useState<Course | null>(null);

  const popular = [...(courses.data ?? [])].sort((a, b) => studentsOf(b) - studentsOf(a));
  const limit = showAll ? 10 : 3;
  const byCategory = categories
    .map((category) => ({
      category,
      courses: popular.filter((c) => c.category === category).slice(0, limit),
    }))
    .filter((group) => group.courses.length > 0);

  const status = (c: Course) => (isStudent ? relation(c.id) : "none");
  const grid = (list: Course[]) => (
    <CourseGrid
      className={gridColumns}
      courses={list}
      teachers={teachers}
      onOpen={setSelected}
      overlay={(c) => <CourseStatusPill status={status(c)} />}
      // enrolled or owned: the price and head count are no longer what the student needs
      showPrice={(c) => status(c) === "none"}
      meta={(c) =>
        status(c) === "none" && (
          <p className="mt-1 font-mono text-2xs uppercase tracking-[0.14em] text-muted-foreground">
            {studentsOf(c)} {t("dashboard.studentCount")}
          </p>
        )
      }
    />
  );

  const onSaved = (updated: Course) => {
    setSelected(updated);
    queryClient.setQueryData<Course[]>(["/api/courses"], (prev) =>
      prev?.map((c) => (c.id === updated.id ? { ...c, ...updated } : c)),
    );
  };

  return (
    <>
      <PageHeader crumb={t("dashboard.breadcrumb")} />

      <div className="p-8 space-y-8 animate-reveal">
        {badges && <BadgeStrip badges={badges} />}
        {!isAdmin && (
          <section className="space-y-4">
            <SectionHeader title={t("dashboard.recommendedCourses")} />
            {recommended.isError ? (
              <LoadFailed />
            ) : recommended.isPending ? (
              <div className={`${box} animate-pulse`}>{t("dashboard.loadingCourses")}</div>
            ) : recommended.data.length === 0 ? (
              <div className={box}>{t("dashboard.noRecommendedCourses")}</div>
            ) : (
              grid(recommended.data)
            )}
          </section>
        )}

        <section className="space-y-6">
          <SectionHeader
            title={t("dashboard.popularCourses")}
            right={
              <button
                type="button"
                aria-expanded={showAll}
                onClick={() => setShowAll(!showAll)}
                className="text-xs font-mono text-accent hover:underline"
              >
                {showAll ? t("dashboard.showLess") : t("dashboard.showMore")}
              </button>
            }
          />
          {courses.isError ? (
            <LoadFailed />
          ) : courses.isPending ? (
            <div className={`${box} animate-pulse`}>{t("dashboard.loadingCourses")}</div>
          ) : popular.length === 0 ? (
            <div className={box}>{t("dashboard.noCoursesFound")}</div>
          ) : (
            <>
              {grid(popular.slice(0, limit))}
              {byCategory.length > 0 && (
                <div className="space-y-6 pt-4 border-t border-border/50">
                  <h2 className="text-lg font-bold uppercase tracking-tight text-muted-foreground">
                    {t("dashboard.byCategory")}
                  </h2>
                  {byCategory.map((group) => (
                    <section
                      key={group.category}
                      className="space-y-6 border border-border/50 rounded-lg p-4 bg-background/30"
                    >
                      <div className="flex items-center justify-between border-b border-border/50 pb-2">
                        <h3 className="text-sm font-bold uppercase tracking-wider text-accent">
                          {dynamicLabel("categories", group.category)}
                        </h3>
                        <Link
                          to="/katalog"
                          search={{ category: group.category }}
                          className="text-xs font-mono text-accent hover:underline"
                        >
                          {t("dashboard.showMore")}
                        </Link>
                      </div>
                      {grid(group.courses)}
                    </section>
                  ))}
                </div>
              )}
            </>
          )}
        </section>
      </div>

      {selected && (
        <CourseDetailModal
          course={selected}
          onClose={() => setSelected(null)}
          teachers={teachers}
          categories={categories}
          onSaved={onSaved}
          relation={relation(selected.id)}
          onJoin={() => joinCourse(selected.id, t)}
          onLeave={() => leaveCourse(selected.id, t)}
        />
      )}
    </>
  );
}
