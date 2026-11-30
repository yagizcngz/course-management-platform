// Course rules every view shares: cover images, a participant's standing on a course, teacher branches,
// refund notes and form values. Pure functions over the shapes in ./api.
import { API_BASE, type Course, type Enrollment, type TeacherSummary } from "./api.ts";

/** Topic, teaching language and subtitles as the course forms edit them. */
export interface CourseExtras {
  topic: string;
  language: string;
  subtitles: string[];
}

export const emptyExtras: CourseExtras = { topic: "", language: "tr", subtitles: [] };

export const extrasOf = (
  c: Pick<Course, "topic" | "language" | "subtitleLanguages">,
): CourseExtras => ({
  topic: c.topic ?? "",
  language: c.language || "tr",
  subtitles: (c.subtitleLanguages ?? "").split(",").filter(Boolean),
});

/** The request fields; the API drops unknown codes and a subtitle in the teaching language. */
export const extrasBody = (e: CourseExtras) => ({
  topic: e.topic.trim() || null,
  language: e.language,
  subtitleLanguages: e.subtitles.filter((s) => s !== e.language).join(",") || null,
});

/** A teacher's branches; `branch` may hold several, comma-separated ("Yazılım, Matematik"). */
export const getTeacherBranches = (t: Pick<TeacherSummary, "branch">) =>
  (t.branch || "")
    .split(",")
    .map((b) => b.trim())
    .filter(Boolean);

export const getTeacherFullName = (t: Pick<TeacherSummary, "firstName" | "lastName">) =>
  `${t.firstName || ""} ${t.lastName || ""}`.trim();

// Returns teachers in the same branch as a category. Teachers whose branch is empty do not match any
// category: they must select a branch in their profile first.
export const getTeachersInBranch = <T extends Pick<TeacherSummary, "branch">>(
  teachers: T[],
  category: string,
) => {
  const target = category.trim().toLowerCase();
  if (!target) return [];
  return teachers.filter((t) => getTeacherBranches(t).some((b) => b.toLowerCase() === target));
};

export const resolveImageSrc = (url: string) =>
  url.startsWith("http") || url.startsWith("data:") ? url : `${API_BASE}${url}`;

export const getCourseImage = (c: Pick<Course, "id" | "imageUrl">) =>
  c.imageUrl
    ? resolveImageSrc(c.imageUrl)
    : // the id keeps every course's stock photo distinct and the same on every page
      `https://picsum.photos/seed/ekurs-${c.id}/800/450`;

/** A course's rows in an enrollment list. */
export const getCourseEnrollments = <E extends Pick<Enrollment, "courseId">>(
  course: Pick<Course, "id">,
  enrollments: E[],
) => enrollments.filter((e) => e.courseId === course.id);

/** Where a student stands in a course; every view derives it from the enrollment's percent. */
export type CourseStatus = "completed" | "inProgress" | "notStarted";
export const courseStatus = (percent: number | undefined): CourseStatus =>
  (percent ?? 0) >= 100 ? "completed" : (percent ?? 0) > 0 ? "inProgress" : "notStarted";

/** Whether a course is the teacher's (by teacher id). */
export const isTaughtBy = (c: Pick<Course, "teacherId">, teacherId: number | null | undefined) =>
  teacherId != null && c.teacherId === teacherId;

/**
 * Whether the course's teacher was deleted: it has a teacher id that the loaded teacher list
 * (deleted teachers are filtered out by the API) lacks. Such a course cannot be bought.
 */
export const teacherGone = (teacherId: number | null, teachers: Pick<TeacherSummary, "id">[]) =>
  teacherId != null && teachers.length > 0 && !teachers.some((t) => t.id === teacherId);

/** The student's enrollment in a course. */
export const findEnrollment = <E extends Pick<Enrollment, "courseId">>(
  list: E[],
  courseId: number,
) => list.find((e) => e.courseId === courseId);

/**
 * A participant's standing on a course, the one rule every view reads: enrolled (by progress),
 * "owned" (bought or finished earlier but not enrolled now: rejoining is free, buying again is
 * blocked, as on the API), "none", or "unknown" while the participant's lists have not loaded.
 */
export type CourseRelation = CourseStatus | "owned" | "none" | "unknown";
export const courseRelation = (
  courseId: number,
  myCourses: Pick<Enrollment, "courseId" | "progressPercent">[],
  ownedIds: number[],
): CourseRelation => {
  const enrollment = findEnrollment(myCourses, courseId);
  if (enrollment) return courseStatus(enrollment.progressPercent);
  return ownedIds.includes(courseId) ? "owned" : "none";
};
export const isEnrolledIn = (r: CourseRelation) => r !== "owned" && r !== "none" && r !== "unknown";

/** An unrefunded purchase from /api/wallet/me (`purchases`), with the API's refund verdict. */
export interface ActivePurchase {
  courseId: number;
  /** The course title at purchase time. */
  title: string;
  purchasedAt: string;
  refundableUntil: string;
  refundable: boolean;
  /** Refunded once already: buying it again is final. */
  refundedBefore: boolean;
}

/** Why a purchase cannot be refunded (or the deadline if it can), as a locale key and its values. */
export const refundNote = (p: ActivePurchase, days: number, date: (raw: string) => string) =>
  p.refundable
    ? { key: "lessons.refundHint", values: { date: date(p.refundableUntil) } }
    : p.refundedBefore
      ? { key: "lessons.refundUsed", values: {} }
      : { key: "lessons.refundClosed", values: { days, date: date(p.refundableUntil) } };

// Form price text → number; blank, non-numeric or negative is null (never silently 0, which would make the course free)
export const parsePrice = (text: string): number | null => {
  const n = text.trim() === "" ? NaN : Number(text);
  return Number.isFinite(n) && n >= 0 ? n : null;
};
