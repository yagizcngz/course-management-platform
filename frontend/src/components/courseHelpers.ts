// canlı derlemede VITE_API_BASE verilir (ör. https://api.ekurs.example); yoksa yerel API. Node testlerinde env yok.
// demo build: same origin, answered in the browser by src/demo/install.ts
export const API_BASE: string =
  import.meta.env?.VITE_DEMO === "true"
    ? ""
    : import.meta.env?.VITE_API_BASE || "http://localhost:5157";

// --- DİNAMİK KATEGORİ SİSTEMİ ---
// Artık kategoriler backend'den dinamik olarak çekiliyor.
export interface CategoryDto {
  id: number;
  name: string;
  description?: string;
}

/** Category name -> its sub-categories, from the fixed taxonomy the API serves with each category. */
export const fetchSubCategories = async (): Promise<Record<string, string[]>> => {
  try {
    const res = await fetch(`${API_BASE}/api/categories`);
    if (!res.ok) return {};
    const data: { name?: string; Name?: string; subCategories?: string[] }[] = await res.json();
    return Object.fromEntries(data.map((c) => [c.name || "", c.subCategories ?? []]));
  } catch {
    return {};
  }
};

// public endpoint: no token needed
export const fetchCategories = async (): Promise<string[]> => {
  try {
    const res = await fetch(`${API_BASE}/api/categories`);
    if (!res.ok) return [];
    const data: CategoryDto[] = await res.json();
    return data.map((c) => c.name || "");
  } catch {
    // the category list is optional on every page that asks; a failure leaves it empty
    return [];
  }
};

export interface CourseData {
  id?: string | number;
  title?: string;
  category?: string;
  price?: string | number;
  instructor?: string;
  // --- YENİ EKLENEN ALANLAR ---
  teacherId?: string | number | null;
  maxCapacity?: string | number;
  image?: string;
  imageUrl?: string;
  thumbnail?: string;
  description?: string;
  subCategory?: string | null;
  level?: string | null;
  /** Free tag under the sub-category, such as "Python". */
  topic?: string | null;
  /** Teaching language and comma separated subtitle languages (ISO codes, see lib/courseFilters). */
  language?: string | null;
  subtitleLanguages?: string | null;
  /** When the course was added (the API sends it; the catalogue's "new" row uses it). */
  createdAt?: string;
}

/** Topic, teaching language and subtitles as the course forms edit them. */
export interface CourseExtras {
  topic: string;
  language: string;
  subtitles: string[];
}

export const emptyExtras: CourseExtras = { topic: "", language: "tr", subtitles: [] };

export const extrasOf = (c: CourseData): CourseExtras => ({
  topic: c.topic ?? "",
  language: c.language || "tr",
  subtitles: (c.subtitleLanguages ?? "").split(",").filter(Boolean),
});

/** The request fields; the API drops unknown codes and a subtitle in the teaching language. */
export const extrasBody = (e: CourseExtras) => ({
  Topic: e.topic.trim() || null,
  Language: e.language,
  SubtitleLanguages: e.subtitles.filter((s) => s !== e.language).join(",") || null,
});

export interface EnrollmentDto {
  id?: string | number;
  studentFullName?: string;
  studentNumber?: string;
  courseTitle?: string;
  courseId?: string | number;
  course?: CourseData;
  enrollmentDate?: string;
  status?: string;
  /** Only on the student's own list (/api/enrollments/my-courses). */
  progressPercent?: number;
  completedLessons?: number;
  totalLessons?: number;
  completedAt?: string | null;
}

// --- YENİ EKLENEN TİP ---
// /api/teachers'tan dönen öğretmen listesini karşılıyor. Kurs düzenleme formundaki
// öğretmen seçim dropdown'ı ve "Eğitmen Profili" (foto + bio) eşleştirmesi bunu kullanır.
export interface TeacherLiteDto {
  id?: string | number;
  userId?: string | number;
  firstName?: string;
  lastName?: string;
  email?: string;
  branch?: string;
  profilePictureUrl?: string;
  aboutMe?: string;
  /** Only on /api/teachers/public: the courses this teacher gives. */
  courses?: { id: number; title: string; category: string }[];
}

/** A teacher's branches; `Branch` may hold several, comma-separated ("Yazılım, Matematik"). */
export const getTeacherBranches = (t: TeacherLiteDto) =>
  (t.branch || "")
    .split(",")
    .map((b) => b.trim())
    .filter(Boolean);

/** Guest-safe teacher list (no e-mail), with each teacher's courses. [] on failure. */
export const getTeacherFullName = (t: TeacherLiteDto) =>
  `${t.firstName || ""} ${t.lastName || ""}`.trim();

// Bir kategoriyle aynı branştaki öğretmenleri döndürür. Branşı boş/tanımsız olan
// öğretmenler hiçbir kategoriyle eşleşmez — önce profillerinden branş seçmeleri gerekir.
export const getTeachersInBranch = (teachers: TeacherLiteDto[], category: string) => {
  const target = category.trim().toLowerCase();
  if (!target) return [];
  return teachers.filter((t) => getTeacherBranches(t).some((b) => b.toLowerCase() === target));
};

export const resolveImageSrc = (url: string) =>
  url.startsWith("http") || url.startsWith("data:") ? url : `${API_BASE}${url}`;

export const getCourseImage = (c: CourseData, index: number) => {
  const explicit = c.imageUrl || c.image || c.thumbnail;
  if (explicit) return resolveImageSrc(explicit);
  // the id keeps every course's stock photo distinct and the same on every page
  const id = c.id;
  const title = (c.title || "").toString().trim().toLowerCase().replace(/\s+/g, "-");
  const seed = id != null ? `ekurs-${id}` : title.slice(0, 40) || `ekurs-index-${index}`;
  return `https://picsum.photos/seed/${encodeURIComponent(seed)}/800/450`;
};

export const getCourseEnrollments = (course: CourseData, enrollments: EnrollmentDto[]) => {
  const courseId = course.id;
  const title = (course.title || "").trim().toLowerCase();
  return enrollments.filter((e) => {
    const enrCourseId = e.courseId;
    // Id ile eşleşme; enrollment'ta courseId yoksa başlığa düşülür.
    if (enrCourseId != null && courseId != null) {
      return String(enrCourseId) === String(courseId);
    }
    if (!title) return false;
    const enrTitle = (e.courseTitle || "").trim().toLowerCase();
    return enrTitle === title;
  });
};

/** Where a student stands in a course; every view derives it from the enrollment's percent. */
export type CourseStatus = "completed" | "inProgress" | "notStarted";
export const courseStatus = (percent: number | undefined): CourseStatus =>
  (percent ?? 0) >= 100 ? "completed" : (percent ?? 0) > 0 ? "inProgress" : "notStarted";

/** Whether a course is the teacher's: by teacher id, or by instructor name only while there is no teacher row. */
export const isTaughtBy = (c: CourseData, teacherId: unknown, instructorName: string) =>
  teacherId != null && teacherId !== ""
    ? String(c.teacherId) === String(teacherId)
    : !!instructorName && c.instructor === instructorName;

/**
 * Whether the course's teacher was deleted: it has a teacher id that the loaded teacher list
 * (deleted teachers are filtered out by the API) lacks. Such a course cannot be bought.
 */
export const teacherGone = (teacherId: unknown, teachers: TeacherLiteDto[]) =>
  teacherId != null &&
  teacherId !== "" &&
  teachers.length > 0 &&
  !teachers.some((t) => String(t.id) === String(teacherId));

/** The student's enrollment in a course, whatever id casing the API sent. */
export const findEnrollment = (list: EnrollmentDto[], courseId: unknown) =>
  courseId == null || courseId === ""
    ? undefined
    : list.find((e) => String(e.courseId ?? e.course?.id) === String(courseId));

/**
 * A participant's standing on a course, the one rule every view reads: enrolled (by progress),
 * "owned" (bought or finished earlier but not enrolled now: rejoining is free, buying again is
 * blocked, as on the API) or "none".
 */
export type CourseRelation = CourseStatus | "owned" | "none";
export const courseRelation = (
  courseId: unknown,
  myCourses: EnrollmentDto[],
  ownedIds: number[],
): CourseRelation => {
  const enrollment = findEnrollment(myCourses, courseId);
  if (enrollment) return courseStatus(enrollment.progressPercent);
  return ownedIds.includes(Number(courseId)) ? "owned" : "none";
};
export const isEnrolledIn = (r: CourseRelation) => r !== "owned" && r !== "none";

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
