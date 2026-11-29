// TanStack Query hooks for the lists several pages share. Each query key starts with the API path, so
// `queryClient.invalidateQueries({ queryKey: ["/api/enrollments"] })` refreshes every view of it.
import i18next from "i18next";
import { useMemo } from "react";
import { keepPreviousData, useQuery } from "@tanstack/react-query";
import {
  API_BASE,
  type BranchRequest,
  type Category,
  type Course,
  type CourseLessons,
  type Enrollment,
  type MyWallet,
  type PendingCounts,
  type Profile,
  type ReportSummary,
  type SalesSummary,
  type SystemSetting,
  type Teacher,
  type TeachingRequest,
  type UnreadCounts,
} from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";

/** GET with the session token; a non-2xx answer throws the API's message (translated). */
export async function getJson<T>(path: string): Promise<T> {
  const res = await fetch(`${API_BASE}${path}`, { headers: authHeaders() });
  if (!res.ok) throw new Error(await readError(res, i18next.t("common.loadFailed")));
  return (await res.json()) as T;
}

/** Rows per page on the admin lists (the API's default too). */
export const PAGE_SIZE = 20;

export interface Page<T> {
  items: T[];
  /** Rows before paging, from the X-Total-Count header. */
  total: number;
}

/** One page of a paged list endpoint (`page` from 1); empty parameters are left out. */
export async function getPage<T>(
  path: string,
  page: number,
  pageSize: number,
  params: Record<string, string | number | boolean | undefined> = {},
): Promise<Page<T>> {
  const query = new URLSearchParams();
  for (const [k, v] of Object.entries(params))
    if (v !== undefined && v !== "") query.set(k, String(v));
  query.set("page", String(page));
  query.set("pageSize", String(pageSize));
  const res = await fetch(`${API_BASE}${path}?${query}`, { headers: authHeaders() });
  if (!res.ok) throw new Error(await readError(res, i18next.t("common.loadFailed")));
  const items = (await res.json()) as T[];
  return { items, total: Number(res.headers.get("X-Total-Count") ?? items.length) };
}

/** A page of a paged list; the previous page stays on screen while the next one loads. */
export const usePagedList = <T>(
  path: string,
  page: number,
  params: Record<string, string | number | boolean | undefined> = {},
  pageSize = PAGE_SIZE,
) =>
  useQuery({
    queryKey: [path, { page, pageSize, ...params }],
    queryFn: () => getPage<T>(path, page, pageSize, params),
    placeholderData: keepPreviousData,
  });

/** One course's enrollments (names only for its teacher and admins); off until `enabled`. */
export const useCourseEnrollments = (courseId: number, enabled: boolean) =>
  useQuery({
    queryKey: ["/api/enrollments", { courseId }],
    // shortcut: the first 100 participants only (the API's largest page); page the list if a course outgrows it
    queryFn: async () =>
      (await getPage<Enrollment>("/api/enrollments", 1, 100, { courseId })).items,
    enabled,
  });

/** A course's syllabus and the viewer's access and progress; a failed load is an error, not "no lessons". */
export const useCourseLessons = (courseId: number) =>
  useQuery({
    queryKey: [`/api/courses/${courseId}/lessons`],
    queryFn: () => getJson<CourseLessons>(`/api/courses/${courseId}/lessons`),
  });

const noCategories: Category[] = [];

/** The category rows (forms send their ids) and their names; empty while loading or after a failure. */
export const useCategories = () => {
  const { data = noCategories, isError } = useQuery({
    queryKey: ["/api/categories"],
    queryFn: () => getJson<Category[]>("/api/categories"),
  });
  return useMemo(() => ({ list: data, names: data.map((c) => c.name), isError }), [data, isError]);
};

/** Every teacher (admins and teachers); the list stays whole for course pickers and in-browser search. */
export const useTeachers = () =>
  useQuery({ queryKey: ["/api/teachers"], queryFn: () => getJson<Teacher[]>("/api/teachers") });

/** Admin report totals; months are counted in the viewer's time zone, like the chart labels. */
export const useReport = () => {
  const tz = Intl.DateTimeFormat().resolvedOptions().timeZone;
  return useQuery({
    queryKey: ["/api/dashboard/report", { tz }],
    queryFn: () => getJson<ReportSummary>(`/api/dashboard/report?tz=${encodeURIComponent(tz)}`),
  });
};

/** Admin sales summary from the wallet records (refunds deducted). */
export const useSalesSummary = () =>
  useQuery({
    queryKey: ["/api/wallet/summary"],
    queryFn: () => getJson<SalesSummary>("/api/wallet/summary"),
  });

/** The signed-in account (/api/profile/me). */
export const useProfile = (enabled = true) =>
  useQuery({
    queryKey: ["/api/profile/me"],
    queryFn: () => getJson<Profile>("/api/profile/me"),
    enabled,
  });

/** The viewer's wallet: balance, owned courses and refundable purchases; off until `enabled`. */
export const useMyWallet = (enabled = true) =>
  useQuery({
    queryKey: ["/api/wallet/me"],
    queryFn: () => getJson<MyWallet>("/api/wallet/me"),
    enabled,
  });

/** The signed-in participant's enrollments with their progress; off until `enabled`. */
export const useMyEnrollments = (enabled = true) =>
  useQuery({
    queryKey: ["/api/enrollments/my-courses"],
    queryFn: () => getJson<Enrollment[]>("/api/enrollments/my-courses"),
    enabled,
  });

/** The signed-in teacher's own courses; off until `enabled`. */
export const useTaughtCourses = (enabled = true) =>
  useQuery({
    queryKey: ["/api/teachers/me/courses"],
    queryFn: () => getJson<Course[]>("/api/teachers/me/courses"),
    enabled,
  });

/** Admin system settings (key, value, description). */
export const useSystemSettings = () =>
  useQuery({
    queryKey: ["/api/systemsettings"],
    queryFn: () => getJson<SystemSetting[]>("/api/systemsettings"),
  });

/** Admin: pending request counts per kind (the Requests tabs). */
export const usePendingCounts = (enabled = true, refetchInterval?: number) =>
  useQuery({
    queryKey: ["/api/dashboard/pending-requests"],
    queryFn: () => getJson<PendingCounts>("/api/dashboard/pending-requests"),
    enabled,
    refetchInterval,
  });

/** Unread direct messages and pending friend requests, polled every 20 s (the conversation list's rate). */
export const useUnreadCounts = (enabled = true) =>
  useQuery({
    queryKey: ["/api/messages/unread-count"],
    queryFn: () => getJson<UnreadCounts>("/api/messages/unread-count"),
    enabled,
    refetchInterval: 20_000,
  });

/** Admin: every request to teach a course. */
export const useTeachingRequests = () =>
  useQuery({
    queryKey: ["/api/teachingrequests"],
    queryFn: () => getJson<TeachingRequest[]>("/api/teachingrequests"),
  });

/** Admin: teachers' branch change requests, pending first. */
export const useBranchRequests = () =>
  useQuery({
    queryKey: ["/api/teachers/branch-requests"],
    queryFn: () => getJson<BranchRequest[]>("/api/teachers/branch-requests"),
  });

/** The whole course list (unpaged: the catalogue filters and searches it in the browser). */
export const useCourses = () =>
  useQuery({ queryKey: ["/api/courses"], queryFn: () => getJson<Course[]>("/api/courses") });
