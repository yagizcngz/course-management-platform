import { ListOrdered } from "lucide-react";
import { useTranslation } from "react-i18next";
import { useCourseLessons } from "@/hooks/queries";
import { SectionHeading } from "./SectionHeading";

/** The public syllabus: lesson titles for everyone (video links stay on the course page). */
export function CourseSyllabus({ courseId }: { courseId: number }) {
  const { t } = useTranslation();
  const { data, isError } = useCourseLessons(courseId);
  const lessons = data?.lessons;

  return (
    <section>
      <SectionHeading icon={ListOrdered}>
        {t("courseModal.syllabus")}
        {!!lessons?.length && (
          <span className="ml-auto font-mono text-2xs font-medium uppercase tracking-[0.14em] text-muted-foreground">
            {t("courseModal.lessonCount", { count: lessons.length })}
          </span>
        )}
      </SectionHeading>
      {isError ? (
        <p role="alert" className="text-sm text-destructive">
          {t("common.loadFailed")}
        </p>
      ) : !lessons ? (
        <div className="space-y-2" aria-busy="true">
          {[0, 1, 2].map((i) => (
            <div key={i} className="h-12 animate-pulse rounded-lg bg-muted" />
          ))}
        </div>
      ) : lessons.length === 0 ? (
        <p className="text-sm text-muted-foreground">{t("lessons.empty")}</p>
      ) : (
        <ol className="divide-y divide-border overflow-hidden rounded-xl border border-border bg-background">
          {lessons.map((l, i) => (
            <li key={l.id} className="flex gap-4 px-4 py-3">
              <span className="pt-0.5 font-mono text-xs tabular-nums text-muted-foreground">
                {String(i + 1).padStart(2, "0")}
              </span>
              <div className="min-w-0 flex-1">
                <p className="text-sm font-medium text-foreground break-words [overflow-wrap:anywhere]">
                  {l.title}
                </p>
                {l.description && (
                  <p className="mt-0.5 text-sm leading-6 text-muted-foreground break-words [overflow-wrap:anywhere]">
                    {l.description}
                  </p>
                )}
              </div>
            </li>
          ))}
        </ol>
      )}
    </section>
  );
}
