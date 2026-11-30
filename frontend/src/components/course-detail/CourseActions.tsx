import { useState, type ReactNode } from "react";
import { BookOpen, CheckCircle2, MoreVertical } from "lucide-react";
import { useTranslation } from "react-i18next";
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover";
import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from "@/components/ui/alert-dialog";
import { API_BASE } from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";
import { isEnrolledIn, type CourseRelation } from "@/lib/courses";
import { formatTry } from "@/lib/utils";

const primary =
  "flex items-center gap-1.5 text-xs font-medium bg-primary text-primary-foreground rounded-md px-4 py-1.5 hover:opacity-90 transition-opacity";

/** The "⋮" menu beside a student's or teacher's main course action. */
function MoreMenu({ children }: { children: ReactNode }) {
  const { t } = useTranslation();
  return (
    <Popover>
      <PopoverTrigger asChild>
        <button
          type="button"
          aria-label={t("courseModal.moreActions")}
          className="flex items-center justify-center size-8 border border-border rounded-md hover:bg-muted transition-colors"
        >
          <MoreVertical className="size-4 text-muted-foreground" />
        </button>
      </PopoverTrigger>
      <PopoverContent className="w-40 p-2 z-300" align="end">
        {children}
      </PopoverContent>
    </Popover>
  );
}

/**
 * A viewer's course action: watch (and leave) when enrolled, otherwise buy, join or rejoin; a teacher of
 * the course's branch can also ask to teach it.
 */
export function CourseActions({
  courseId,
  title,
  price,
  relation,
  purchaseBlocked,
  canAskToTeach,
  onOpenPage,
  onJoin,
  onLeave,
  notify,
}: {
  courseId: number;
  title: string;
  price: number;
  relation: CourseRelation;
  purchaseBlocked: boolean;
  canAskToTeach: boolean;
  onOpenPage: () => void;
  onJoin?: () => void;
  onLeave?: () => void;
  notify: (type: "success" | "error", text: string) => void;
}) {
  const { t } = useTranslation();
  const [leaveOpen, setLeaveOpen] = useState(false);
  const needsPurchase = price > 0 && relation !== "owned";

  const askToTeach = async () => {
    try {
      const res = await fetch(`${API_BASE}/api/teachingrequests`, {
        method: "POST",
        headers: authHeaders(),
        body: JSON.stringify({ courseId }),
      });
      if (res.ok) notify("success", t("requests.sentSuccess"));
      else notify("error", await readError(res, t("requests.sentFailed")));
    } catch {
      notify("error", t("courses.errors.serverError"));
    }
  };

  if (isEnrolledIn(relation))
    return (
      <div className="flex items-center gap-3">
        <span className="flex items-center gap-1.5 text-xs font-medium border border-accent text-accent rounded-md px-3 py-1.5 bg-accent/5">
          <CheckCircle2 className="size-3.5" />
          {relation === "completed" ? t("myCourses.completedBadge") : t("courseModal.enrolled")}
        </span>
        <button type="button" onClick={onOpenPage} className={primary}>
          {t("lessons.watch")}
        </button>
        {onLeave && (
          <>
            <MoreMenu>
              <button
                type="button"
                onClick={() => setLeaveOpen(true)}
                className="flex w-full items-center gap-1.5 text-xs font-medium text-destructive rounded-md px-3 py-2 hover:bg-destructive/10 transition-colors"
              >
                {t("courseModal.leaveCourse")}
              </button>
            </MoreMenu>
            <AlertDialog open={leaveOpen} onOpenChange={setLeaveOpen}>
              <AlertDialogContent>
                <AlertDialogHeader>
                  <AlertDialogTitle>{t("courseModal.leaveConfirmTitle")}</AlertDialogTitle>
                  <AlertDialogDescription>
                    {t("courseModal.leaveConfirmBody", { course: title })}
                  </AlertDialogDescription>
                </AlertDialogHeader>
                <AlertDialogFooter>
                  <AlertDialogCancel>{t("common.cancel")}</AlertDialogCancel>
                  <AlertDialogAction
                    onClick={() => onLeave()}
                    className="bg-destructive text-white hover:bg-destructive/90"
                  >
                    {t("courseModal.leaveCourse")}
                  </AlertDialogAction>
                </AlertDialogFooter>
              </AlertDialogContent>
            </AlertDialog>
          </>
        )}
      </div>
    );

  return (
    <div className="flex items-center gap-3">
      {/* paid courses are bought on the course page; owned ones are rejoined for free */}
      {purchaseBlocked ? (
        <p className="text-xs text-muted-foreground max-w-xs">
          {t("backendErrors.teacherGonePurchase")}
        </p>
      ) : relation === "unknown" ? null : ( // an owned course must not offer a purchase before the lists load
        <button
          type="button"
          onClick={needsPurchase || !onJoin ? onOpenPage : onJoin}
          className={primary}
        >
          {needsPurchase
            ? t("lessons.buyFor", { price: formatTry(price) })
            : relation === "owned"
              ? t("courseModal.rejoinFree")
              : t("courseModal.joinCourse")}
        </button>
      )}
      {canAskToTeach && (
        <MoreMenu>
          <button
            type="button"
            onClick={askToTeach}
            className="flex w-full items-center gap-1.5 text-xs font-medium text-primary rounded-md px-3 py-2 hover:bg-primary hover:text-primary-foreground active:bg-primary/90 transition-colors"
          >
            <BookOpen className="size-3.5" />
            {t("courseModal.teachCourse")}
          </button>
        </MoreMenu>
      )}
    </div>
  );
}
