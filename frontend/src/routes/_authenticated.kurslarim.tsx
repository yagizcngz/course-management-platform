import { useState } from "react";
import { createFileRoute, useNavigate } from "@tanstack/react-router";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { BadgeStrip, useBadges } from "@/components/Badges";
import { CourseDetailModal } from "@/components/CourseDetailModal";
import { CourseGrid } from "@/components/CourseGrid";
import { CourseProgressBar, CourseStatusPill } from "@/components/CourseProgressBar";
import { LoadFailed } from "@/components/LoadFailed";
import { PageHeader } from "@/components/PageHeader";
import { getJson, useCategories, useCourses, useTeachers } from "@/hooks/queries";
import { leaveCourse } from "@/hooks/useMyCourses";
import type { Course, Enrollment } from "@/lib/api";
import { courseRelation, courseStatus } from "@/lib/courses";
import { formatDate } from "@/lib/utils";

export const Route = createFileRoute("/_authenticated/kurslarim")({
  component: MyCoursesPage,
});

function MyCoursesPage() {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const badges = useBadges();
  const enrollments = useQuery({
    queryKey: ["/api/enrollments/my-courses"],
    queryFn: () => getJson<Enrollment[]>("/api/enrollments/my-courses"),
  });
  const courses = useCourses();
  const teachers = useTeachers().data ?? [];
  const { names: categories } = useCategories();
  const [selected, setSelected] = useState<Course | null>(null);

  // a course deleted since the enrollment was made has no card to show
  const mine = (enrollments.data ?? []).flatMap((e) => {
    const course = courses.data?.find((c) => c.id === e.courseId);
    return course ? [{ enrollment: e, course }] : [];
  });
  const enrollmentOf = (c: Course) => mine.find((m) => m.course.id === c.id)!.enrollment;
  const isDone = (e: Enrollment) => courseStatus(e.progressPercent) === "completed";
  const sections = [
    {
      key: "ongoing",
      title: t("myCourses.ongoing"),
      empty: t("myCourses.noOngoing"),
      list: mine.filter((m) => !isDone(m.enrollment)),
    },
    {
      key: "completed",
      title: t("myCourses.completed"),
      empty: t("myCourses.noCompleted"),
      list: mine.filter((m) => isDone(m.enrollment)),
    },
  ];
  const failed = enrollments.isError || courses.isError;
  const loading = enrollments.isPending || courses.isPending;

  return (
    <>
      <PageHeader crumb={t("sidebar.myCourses")} />

      <div className="p-4 md:p-8 animate-reveal">
        <h1 className="text-xl font-bold mb-6">{t("dashboard.myCourses")}</h1>
        {badges && (
          <div className="mb-10">
            <BadgeStrip badges={badges} />
          </div>
        )}

        {failed ? (
          <LoadFailed />
        ) : loading ? (
          <div className="text-center py-12 text-muted-foreground">{t("courses.loading")}</div>
        ) : mine.length === 0 ? (
          <div className="text-center py-12 bg-card border rounded-lg shadow-sm">
            <h2 className="text-lg font-medium mb-2">{t("dashboard.noMyCourses")}</h2>
            <p className="text-muted-foreground mb-4">{t("guest.exploreNew")}</p>
            <button
              type="button"
              // the signed-in catalogue, not the public page outside the app
              onClick={() => navigate({ to: "/katalog" })}
              className="bg-primary text-primary-foreground px-4 py-2 rounded-md hover:bg-primary/90"
            >
              {t("guest.exploreCourses")}
            </button>
          </div>
        ) : (
          <div className="space-y-12">
            {sections.map((section) => (
              <section key={section.key} aria-labelledby={`my-${section.key}`}>
                <div className="mb-5 flex items-baseline justify-between gap-4 border-b border-border pb-2">
                  <h2 id={`my-${section.key}`} className="font-serif text-3xl leading-none">
                    {section.title}
                  </h2>
                  <span className="font-mono text-2xs uppercase tracking-[0.16em] text-muted-foreground tabular-nums">
                    {String(section.list.length).padStart(2, "0")}
                  </span>
                </div>
                {section.list.length === 0 ? (
                  <p className="text-sm text-muted-foreground">{section.empty}</p>
                ) : (
                  <CourseGrid
                    courses={section.list.map((m) => m.course)}
                    teachers={teachers}
                    onOpen={setSelected}
                    showPrice={() => false}
                    overlay={(c) => (
                      <CourseStatusPill status={courseStatus(enrollmentOf(c).progressPercent)} />
                    )}
                    footer={(c) => {
                      const e = enrollmentOf(c);
                      return (
                        <>
                          <CourseProgressBar
                            percent={e.progressPercent}
                            label={t("myCourses.lessonsDone", {
                              done: e.completedLessons,
                              total: e.totalLessons,
                            })}
                          />
                          {isDone(e) && e.completedAt && (
                            <p className="mt-1 font-mono text-2xs uppercase tracking-[0.14em] text-muted-foreground">
                              {t("myCourses.completedOn", {
                                date: formatDate(e.completedAt, i18n.language),
                              })}
                            </p>
                          )}
                        </>
                      );
                    }}
                  />
                )}
              </section>
            ))}
          </div>
        )}
      </div>

      {selected && (
        <CourseDetailModal
          course={selected}
          onClose={() => setSelected(null)}
          teachers={teachers}
          categories={categories}
          onSaved={() => queryClient.invalidateQueries({ queryKey: ["/api/courses"] })}
          relation={courseRelation(selected.id, enrollments.data ?? [], [])}
          onLeave={async () => {
            if (await leaveCourse(selected.id, t)) {
              setSelected(null);
              queryClient.invalidateQueries({ queryKey: ["/api/enrollments/my-courses"] });
            }
          }}
        />
      )}
    </>
  );
}
