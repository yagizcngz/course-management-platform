import { dynamicLabel } from "@/lib/dynamicText";
import { useCallback, useEffect, useMemo, useState } from "react";
import { useTranslation } from "react-i18next";
import { API_BASE, fetchCategories, type PublicTeacher } from "@/lib/api";
import type { LandingCourse, OutlineLesson } from "@/components/landing/shared";

/** Fetches JSON and returns null on any failure, so one bad endpoint cannot crash the page. */
export async function getJson<T>(url: string): Promise<T | null> {
  try {
    const res = await fetch(url);
    return res.ok ? ((await res.json()) as T) : null;
  } catch {
    return null;
  }
}

/**
 * Guest-safe catalogue data shared by the public pages. Courses come most popular first
 * (the API orders them by enrolment count); null while loading.
 */
export function usePublicCatalog() {
  const { t } = useTranslation();
  const [courses, setCourses] = useState<LandingCourse[] | null>(null);
  // an unreachable API must not read as an empty catalogue
  const [coursesFailed, setCoursesFailed] = useState(false);
  const [categories, setCategories] = useState<string[]>([]);
  const [teachers, setTeachers] = useState<PublicTeacher[]>([]);
  // an empty list after a failed or empty fetch must read "no instructors", not "loading" forever
  const [teachersLoaded, setTeachersLoaded] = useState(false);
  const [teachersFailed, setTeachersFailed] = useState(false);
  const [outline, setOutline] = useState<Record<string, OutlineLesson[]>>({});

  useEffect(() => {
    getJson<LandingCourse[]>(`${API_BASE}/api/Courses`).then((data) => {
      setCourses(Array.isArray(data) ? data : []);
      setCoursesFailed(!Array.isArray(data));
    });
    fetchCategories().then(setCategories);
    getJson<PublicTeacher[]>(`${API_BASE}/api/teachers/public`).then((data) => {
      setTeachers(Array.isArray(data) ? data : []);
      setTeachersFailed(!Array.isArray(data));
      setTeachersLoaded(true);
    });
    getJson<Record<string, OutlineLesson[]>>(`${API_BASE}/api/lessons/outline`).then(
      (data) => data && setOutline(data),
    );
  }, []);

  const label = useCallback(
    (kind: "categories" | "courses" | "subCategories" | "topics", value: string) =>
      dynamicLabel(kind, value),
    // eslint-disable-next-line react-hooks/exhaustive-deps -- t changes with the language, and so must the labels
    [t],
  );

  /** The course description in the current language, falling back to the stored text. */
  const describe = useCallback(
    (c: LandingCourse) => dynamicLabel("descriptions", c.title, c.description),
    // eslint-disable-next-line react-hooks/exhaustive-deps -- t changes with the language, and so must the labels
    [t],
  );

  // search also reads each course's lesson titles and its teacher's branch and bio
  const extra = useMemo(() => {
    const byTeacher = new Map(
      teachers.map((m) => [String(m.id), `${m.branch ?? ""} ${m.aboutMe ?? ""}`]),
    );
    // titles, descriptions and field names in both languages, so "calculus" and "kalkülüs" both
    // match in either UI language
    const both = (kind: string, value?: string | null) =>
      value
        ? ["tr", "en"]
            .map((lng) => t(`dynamic.${kind}.${value}`, { lng, defaultValue: value }))
            .join(" ")
        : "";
    return (c: LandingCourse) =>
      `${(outline[c.id] ?? []).map((l) => l.title).join(" ")} ${byTeacher.get(String(c.teacherId)) ?? ""} ${both("categories", c.category)} ${both("subCategories", c.subCategory)} ${both("courses", c.title)} ${both("descriptions", c.title)}`;
  }, [teachers, outline, t]);

  return {
    courses,
    coursesFailed,
    categories,
    teachers,
    teachersLoaded,
    teachersFailed,
    outline,
    label,
    describe,
    extra,
  };
}
