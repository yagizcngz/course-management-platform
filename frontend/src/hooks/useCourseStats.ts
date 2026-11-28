import { useEffect, useMemo, useState } from "react";
import { statsById, type StatsById } from "@/lib/courseFilters";
import { loadCourseStats, onCourseStats } from "@/lib/courseStats";
import type { CourseStats } from "@/lib/showcase";

export { refreshCourseStats } from "@/lib/courseStats";

/** Per-course students, ratings and length from GET /api/courses/stats; empty until loaded. */
export function useCourseStats(): { list: CourseStats[]; byId: StatsById } {
  const [list, setList] = useState<CourseStats[]>([]);
  useEffect(() => {
    let off = false;
    const unsubscribe = onCourseStats(setList);
    loadCourseStats().then((s) => !off && setList(s));
    return () => {
      off = true;
      unsubscribe();
    };
  }, []);
  const byId = useMemo(() => statsById(list), [list]);
  return { list, byId };
}
