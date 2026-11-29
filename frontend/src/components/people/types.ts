import type { Student, Teacher } from "@/lib/api";
import type { useCategories } from "@/hooks/queries";

export type PersonKind = "student" | "teacher";
export type Person = Student | Teacher;
/** The teacher-only branch picker data; students pass nothing. */
export type Branches = ReturnType<typeof useCategories>;

/** Locale namespace and API path segment of a kind. */
export const nsOf = (kind: PersonKind) => (kind === "student" ? "students" : "teachers");

export const isTeacher = (p: Person): p is Teacher => "courseCount" in p;

/** Active: enrolled somewhere (student) or giving at least one course (teacher). */
export const isActive = (p: Person) => (isTeacher(p) ? p.courseCount : p.enrollmentCount) > 0;

export const fullNameOf = (p: Pick<Person, "firstName" | "lastName">) =>
  `${p.firstName || ""} ${p.lastName || ""}`.trim();
