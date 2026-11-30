import i18next from "i18next";
import { useCallback, useEffect } from "react";
import { useQueryClient } from "@tanstack/react-query";
import type { TFunction } from "i18next";
import { toast } from "sonner";
import { authHeaders, getRoleFromToken, isAdminRole, readError, getToken } from "@/lib/auth";
import { API_BASE } from "@/lib/api";
import { useMyEnrollments, useMyWallet } from "@/hooks/queries";
import { courseRelation, type CourseRelation } from "@/lib/courses";
import { refreshCourseStats } from "@/lib/courseStats";

/** Fired after a join, leave, purchase or refund, so every mounted course list refetches. */
const COURSES_CHANGED = "courses-changed";
export const notifyCoursesChanged = () => {
  window.dispatchEvent(new Event(COURSES_CHANGED));
  refreshCourseStats(); // the head counts every course card and modal shows
};

async function enrollment(courseId: number, leave: boolean, t: TFunction) {
  const kind = leave ? "leave" : "join";
  try {
    const res = await fetch(`${API_BASE}/api/enrollments/${kind}/${courseId}`, {
      method: leave ? "DELETE" : "POST",
      headers: authHeaders(),
    });
    if (!res.ok) {
      toast.error(await readError(res, t(`dashboard.alerts.${kind}Error`)));
      return false;
    }
    toast.success(t(`dashboard.alerts.${kind}Success`));
    notifyCoursesChanged();
    return true;
  } catch {
    toast.error(t(`dashboard.alerts.${kind}ErrorGeneric`));
    return false;
  }
}
/** Joins a free or already owned course; true on success. */
export const joinCourse = (courseId: number, t: TFunction) => enrollment(courseId, false, t);
/** Leaves a course; a paid or finished one stays owned and can be rejoined for free. */
export const leaveCourse = (courseId: number, t: TFunction) => enrollment(courseId, true, t);

/**
 * The signed-in participant's enrollments and owned course ids, the single source for a course's
 * status (see `courseRelation`); refetches whenever a course is joined, left, bought or refunded, and
 * says so when either list fails to load (the buttons would otherwise act on a stale status).
 */
export function useMyCourses() {
  const queryClient = useQueryClient();
  // guests and admins neither enrol in nor own courses
  const participant = !!getToken() && !isAdminRole(getRoleFromToken());
  const mine = useMyEnrollments(participant);
  const wallet = useMyWallet(participant);
  const failed = mine.isError || wallet.isError;

  useEffect(() => {
    if (failed) toast.error(i18next.t("common.loadFailed"));
  }, [failed]);

  useEffect(() => {
    const reload = () => {
      queryClient.invalidateQueries({ queryKey: ["/api/enrollments/my-courses"] });
      queryClient.invalidateQueries({ queryKey: ["/api/wallet/me"] });
    };
    window.addEventListener(COURSES_CHANGED, reload);
    window.addEventListener("wallet-changed", reload);
    return () => {
      window.removeEventListener(COURSES_CHANGED, reload);
      window.removeEventListener("wallet-changed", reload);
    };
  }, [queryClient]);

  const myCourses = mine.data;
  const ownedIds = wallet.data?.ownedCourseIds;
  const relation = useCallback(
    (courseId: number): CourseRelation =>
      // loading or failed: "none" would offer an owned course for sale
      participant && (!myCourses || !ownedIds)
        ? "unknown"
        : courseRelation(courseId, myCourses ?? [], ownedIds ?? []),
    [participant, myCourses, ownedIds],
  );
  return { relation };
}
