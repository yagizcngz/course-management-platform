import { API_BASE } from "../components/courseHelpers.ts";
import type { CourseStats } from "./showcase.ts";

// one request per page load: rows, filters and stars only need minutes-old numbers
let request: Promise<CourseStats[]> | null = null;
const listeners = new Set<(stats: CourseStats[]) => void>();

export const loadCourseStats = () =>
  (request ??= fetch(`${API_BASE}/api/courses/stats`)
    .then((r) => (r.ok ? (r.json() as Promise<CourseStats[]>) : Promise.reject(r.status)))
    .catch(() => {
      request = null; // a failed load is retried by the next caller
      return [];
    }));

/** Calls `listener` with fresh numbers after each refresh; returns the unsubscribe function. */
export const onCourseStats = (listener: (stats: CourseStats[]) => void) => {
  listeners.add(listener);
  return () => void listeners.delete(listener);
};

/** Reloads the numbers and hands them to every subscriber, e.g. after the viewer rated a course. */
export const refreshCourseStats = async () => {
  request = null;
  const stats = await loadCourseStats();
  // a failed reload comes back empty: keep the stars already on screen
  if (stats.length) listeners.forEach((l) => l(stats));
};
