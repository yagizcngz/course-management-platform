import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import { createFileRoute } from "@tanstack/react-router";
import { useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { CheckCircle2, Lock, PlayCircle } from "lucide-react";
import { CourseRatingCard } from "@/components/CourseRatingCard";
import { LoadFailed } from "@/components/LoadFailed";
import { PageHeader } from "@/components/PageHeader";
import { TrackedVideo } from "@/components/TrackedVideo";
import { LessonEditor } from "@/components/course-page/LessonEditor";
import { LessonList } from "@/components/course-page/LessonList";
import { PurchaseCard, RefundNote } from "@/components/course-page/Purchase";
import { WatchMeter } from "@/components/course-page/WatchMeter";
import { Button } from "@/components/ui/button";
import { useCourseLessons, useMyWallet } from "@/hooks/queries";
import { API_BASE, type CourseLessons } from "@/lib/api";
import {
  authHeaders,
  getRoleFromToken,
  getToken,
  isAdminRole,
  parseJwt,
  readError,
} from "@/lib/auth";
import { REQUIRED_SHARE, watchedSeconds, watchedShare, type WatchState } from "@/lib/watchProgress";

// development and testing: "Mark complete" works at once, whatever the video did (the API honours
// devOverride only in its Development environment)
const DEV_COMPLETE = import.meta.env.DEV;

export const Route = createFileRoute("/_authenticated/kurs/$id")({
  component: CoursePage,
});

// Converts YouTube link to embeddable address; uploaded files come from the API server
const toPlayable = (url: string) => {
  const yt = url.match(/(?:youtube\.com\/watch\?v=|youtu\.be\/|youtube\.com\/embed\/)([\w-]{11})/);
  if (yt) return { kind: "embed" as const, src: `https://www.youtube.com/embed/${yt[1]}` };
  return { kind: "video" as const, src: url.startsWith("/") ? `${API_BASE}${url}` : url };
};

type Viewed = { state: WatchState; duration: number };

function CoursePage() {
  const courseId = Number(Route.useParams().id);
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const lessonsKey = [`/api/courses/${courseId}/lessons`];
  const { data, error } = useCourseLessons(courseId);
  // admins have no wallet; the purchase card and refund note need one
  const wallet = useMyWallet(!isAdminRole(getRoleFromToken())).data;
  // the lesson the viewer picked; until then (or if it left the course) the first unfinished one
  const [picked, setPicked] = useState<number | null>(null);
  const lessons = data?.lessons ?? [];
  const resume = lessons.find((l) => !data?.completedLessonIds.includes(l.id)) ?? lessons[0];
  const activeId = lessons.some((l) => l.id === picked) ? picked : (resume?.id ?? null);
  // genuine viewing of the open lesson's video; reset whenever another lesson opens
  const [watch, setWatch] = useState<Viewed | null>(null);
  useEffect(() => setWatch(null), [activeId]);

  const reload = () => {
    queryClient.invalidateQueries({ queryKey: lessonsKey });
    queryClient.invalidateQueries({ queryKey: ["/api/wallet/me"] });
  };

  // a lesson counts as done from its button or when its video ends; a video lesson only once
  // REQUIRED_SHARE of it was really watched (the API checks the same numbers)
  const complete = async (lessonId: number, viewed?: Viewed, devOverride = false) => {
    if (!data?.isEnrolled || data.completedLessonIds.includes(lessonId)) return;
    // a video that never loaded has no duration; NaN would not even parse on the API
    const measured = viewed && Number.isFinite(viewed.duration) && viewed.duration > 0;
    try {
      const res = await fetch(`${API_BASE}/api/courses/${courseId}/lessons/${lessonId}/complete`, {
        method: "POST",
        headers: authHeaders(),
        body:
          measured || devOverride
            ? JSON.stringify({
                ...(measured && {
                  watchedSeconds: watchedSeconds(viewed.state, viewed.duration),
                  durationSeconds: Math.ceil(viewed.duration),
                }),
                ...(devOverride && { devOverride: true }),
              })
            : undefined,
      });
      if (!res.ok) throw new Error(await readError(res, t("lessons.completeFailed")));
      const p: { progressPercent: number; completed: boolean } = await res.json();
      queryClient.setQueryData<CourseLessons>(lessonsKey, (d) =>
        d
          ? {
              ...d,
              completedLessonIds: [...d.completedLessonIds, lessonId],
              progressPercent: p.progressPercent,
            }
          : d,
      );
      if (p.completed) toast.success(t("lessons.courseCompleted"));
    } catch (e) {
      toast.error((e as Error).message);
    }
  };

  if (error || !data)
    return (
      <>
        <PageHeader crumb={t("lessons.title")} />
        <div className="p-8 text-sm text-muted-foreground">
          {error ? <LoadFailed message={error.message} /> : t("common.loading")}
        </div>
      </>
    );

  const { course, hasAccess, canEdit, isEnrolled } = data;
  const active = lessons.find((l) => l.id === activeId) ?? null;
  const done = new Set(data.completedLessonIds);
  const owned = wallet?.ownedCourseIds.includes(courseId) ?? false;
  const purchase = wallet?.purchases.find((p) => p.courseId === courseId);
  const viewer = parseJwt(getToken() ?? "")?.sub ?? "";
  const tracked = isEnrolled && !!active?.videoUrl && hasAccess;
  const share = watch ? watchedShare(watch.state, watch.duration) : 0;
  const canComplete = DEV_COMPLETE || !active?.videoUrl || share >= REQUIRED_SHARE;
  const playable = hasAccess && active?.videoUrl ? toPlayable(active.videoUrl) : null;

  return (
    <>
      <PageHeader crumb={course.title} />
      <div className="p-4 md:p-8 max-w-6xl mx-auto w-full grid gap-6 lg:grid-cols-[1fr_320px]">
        <div className="space-y-4 min-w-0">
          <div className="aspect-video w-full bg-night rounded-xl overflow-hidden flex items-center justify-center">
            {active && playable ? (
              <TrackedVideo
                key={playable.src}
                kind={playable.kind}
                src={playable.src}
                title={active.title}
                storageKey={tracked ? `watch:${viewer}:${active.id}` : null}
                guard={!done.has(active.id)}
                onProgress={(state, duration) => setWatch({ state, duration })}
                onEnded={(state, duration) => {
                  if (watchedShare(state, duration) >= REQUIRED_SHARE)
                    complete(active.id, { state, duration });
                }}
              />
            ) : (
              <div className="text-white/70 text-sm flex flex-col items-center gap-2 px-6 text-center">
                {hasAccess ? (
                  <PlayCircle aria-hidden="true" className="size-8" />
                ) : (
                  <Lock aria-hidden="true" className="size-8" />
                )}
                {hasAccess
                  ? lessons.length === 0
                    ? t("lessons.empty")
                    : t("lessons.noVideo")
                  : t("lessons.locked")}
              </div>
            )}
          </div>

          <div className="min-w-0">
            <p className="text-xs font-semibold uppercase tracking-wide text-muted-foreground">
              {course.category} · {course.teacherName || "—"}
            </p>
            <div className="mt-1 flex flex-wrap items-start justify-between gap-3">
              <h1 className="min-w-0 flex-1 text-2xl font-bold tracking-tight break-words [overflow-wrap:anywhere]">
                {active && hasAccess ? active.title : course.title}
              </h1>
              {isEnrolled && active && (
                <Button
                  size="sm"
                  variant={done.has(active.id) ? "secondary" : "default"}
                  disabled={done.has(active.id) || !canComplete}
                  title={
                    canComplete
                      ? undefined
                      : t("lessons.watchNeed", { percent: REQUIRED_SHARE * 100 })
                  }
                  onClick={() =>
                    complete(active.id, active.videoUrl && watch ? watch : undefined, DEV_COMPLETE)
                  }
                  className="shrink-0 rounded-full"
                >
                  <CheckCircle2 className="size-4" />
                  {done.has(active.id) ? t("lessons.completed") : t("lessons.markComplete")}
                </Button>
              )}
            </div>
            {tracked && active && !done.has(active.id) && <WatchMeter share={share} />}
            <p className="text-sm text-muted-foreground mt-2 whitespace-pre-line break-words [overflow-wrap:anywhere]">
              {active && hasAccess ? active.description || "" : course.description}
            </p>
          </div>

          {!hasAccess && (
            <PurchaseCard
              course={course}
              owned={owned}
              balance={wallet?.balance ?? null}
              onDone={reload}
            />
          )}

          {hasAccess && purchase && !canEdit && (
            <RefundNote
              course={course}
              purchase={purchase}
              refundDays={wallet?.refundWindowDays ?? 7}
              onDone={reload}
            />
          )}

          {/* re-read on joining, so a new student can rate right away */}
          <CourseRatingCard key={String(isEnrolled)} courseId={course.id} />

          {canEdit && (
            <LessonEditor courseId={courseId} onChanged={reload} nextOrder={lessons.length + 1} />
          )}
        </div>

        <LessonList data={data} activeId={activeId} onOpen={setPicked} onChanged={reload} />
      </div>
    </>
  );
}
