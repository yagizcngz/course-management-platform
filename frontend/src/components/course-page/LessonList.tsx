import { CheckCircle2, Circle, Lock, Trash2 } from "lucide-react";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { CourseProgressBar } from "@/components/CourseProgressBar";
import { Card, CardContent } from "@/components/ui/card";
import { API_BASE, type CourseLessons, type Lesson } from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";

/** The course's lessons beside the player: progress, the open lesson, and delete for its editors. */
export function LessonList({
  data,
  activeId,
  onOpen,
  onChanged,
}: {
  data: CourseLessons;
  activeId: number | null;
  onOpen: (id: number) => void;
  onChanged: () => void;
}) {
  const { t } = useTranslation();
  const { lessons, hasAccess, canEdit, isEnrolled } = data;
  const done = new Set(data.completedLessonIds);

  const remove = async (lesson: Lesson) => {
    try {
      const res = await fetch(`${API_BASE}/api/courses/${data.course.id}/lessons/${lesson.id}`, {
        method: "DELETE",
        headers: authHeaders(),
      });
      if (!res.ok) return toast.error(await readError(res, t("lessons.deleteFailed")));
      toast.success(t("lessons.deleted"));
      onChanged();
    } catch {
      toast.error(t("lessons.deleteFailed"));
    }
  };

  return (
    <Card className="h-fit">
      <CardContent className="p-0">
        {isEnrolled && (
          <CourseProgressBar
            percent={data.progressPercent}
            label={t("lessons.progress", { done: done.size, total: lessons.length })}
            className="px-4 py-4 border-b"
          />
        )}
        <h2 className="px-4 py-3 border-b text-xs font-semibold uppercase tracking-wide text-muted-foreground">
          {t("lessons.list", { count: lessons.length })}
        </h2>
        {lessons.length === 0 ? (
          <p className="px-4 py-6 text-sm text-muted-foreground">{t("lessons.empty")}</p>
        ) : (
          <ol className="divide-y">
            {lessons.map((l, i) => {
              const current = l.id === activeId && hasAccess;
              return (
                <li key={l.id} className="flex items-center">
                  <button
                    type="button"
                    onClick={() => onOpen(l.id)}
                    disabled={!hasAccess}
                    aria-current={current ? "true" : undefined}
                    className={`flex-1 text-left px-4 py-3 text-sm flex gap-3 items-start disabled:cursor-not-allowed ${current ? "bg-muted font-semibold" : "hover:bg-muted/60"}`}
                  >
                    <span className="text-xs text-muted-foreground tabular-nums w-5 pt-0.5">
                      {i + 1}
                    </span>
                    <span className="flex-1 min-w-0 break-words">{l.title}</span>
                    {!hasAccess && (
                      <Lock aria-hidden="true" className="size-3.5 text-muted-foreground mt-0.5" />
                    )}
                    {isEnrolled &&
                      (done.has(l.id) ? (
                        <CheckCircle2
                          aria-label={t("lessons.completed")}
                          className="size-4 shrink-0 text-gold mt-0.5"
                        />
                      ) : (
                        <Circle aria-hidden="true" className="size-4 shrink-0 text-border mt-0.5" />
                      ))}
                  </button>
                  {canEdit && (
                    <ConfirmDialog
                      title={t("lessons.delete")}
                      description={l.title}
                      confirmLabel={t("lessons.delete")}
                      onConfirm={() => remove(l)}
                    >
                      <button
                        type="button"
                        aria-label={`${t("lessons.delete")}: ${l.title}`}
                        className="px-3 text-muted-foreground hover:text-destructive"
                      >
                        <Trash2 className="size-4" />
                      </button>
                    </ConfirmDialog>
                  )}
                </li>
              );
            })}
          </ol>
        )}
      </CardContent>
    </Card>
  );
}
