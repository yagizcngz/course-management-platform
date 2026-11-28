// TanStack Query hooks for the lists several pages share. Each query key starts with the API path, so
// `queryClient.invalidateQueries({ queryKey: ["/api/enrollments"] })` refreshes every view of it.
import i18next from "i18next";
import { useQuery } from "@tanstack/react-query";
import { API_BASE, type Enrollment } from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";

/** GET with the session token; a non-2xx answer throws the API's message (translated). */
export async function getJson<T>(path: string): Promise<T> {
  const res = await fetch(`${API_BASE}${path}`, { headers: authHeaders() });
  if (!res.ok) throw new Error(await readError(res, i18next.t("common.loadFailed")));
  return (await res.json()) as T;
}

/** One course's enrollments (names only for its teacher and admins); off until `enabled`. */
export const useCourseEnrollments = (courseId: number, enabled: boolean) =>
  useQuery({
    queryKey: ["/api/enrollments", { courseId }],
    queryFn: () => getJson<Enrollment[]>(`/api/enrollments?courseId=${courseId}`),
    enabled,
  });
