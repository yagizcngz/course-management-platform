// The API address and the shapes it answers with. Field names and nullability follow the backend DTOs
// (EdTechApi.Core/DTOs); dates arrive as ISO strings.
import type { ActivePurchase } from "./courses";

// VITE_API_BASE is provided in production build (e.g. https://api.ekurs.example); otherwise local API. No env in Node tests.
// demo build: same origin, answered in the browser by src/demo/install.ts
export const API_BASE: string =
  import.meta.env?.VITE_DEMO === "true"
    ? ""
    : import.meta.env?.VITE_API_BASE || "http://localhost:5157";

/** GET /api/categories (CategoryDto). */
export interface Category {
  id: number;
  name: string;
  description: string | null;
  subCategories: string[];
}

/** GET /api/courses (CourseDto). `teacherName` is null when the course has no teacher or the teacher was deleted. */
export interface Course {
  id: number;
  title: string;
  description: string;
  categoryId: number;
  category: string;
  subCategory: string | null;
  /** Free tag under the sub-category, such as "Python". */
  topic: string | null;
  level: string | null;
  /** Teaching language and comma separated subtitle languages (ISO codes, see lib/courseFilters). */
  language: string;
  subtitleLanguages: string | null;
  price: number;
  maxCapacity: number;
  imageUrl: string | null;
  teacherName: string | null;
  teacherId: number | null;
  isFeatured: boolean;
  createdAt: string;
  deletedAt: string | null;
}

/**
 * GET /api/enrollments (EnrollmentDto). Rows the caller may not see come back with studentId 0 and empty
 * name and number; progress fields are filled only on /api/enrollments/my-courses.
 */
export interface Enrollment {
  id: number;
  studentId: number;
  studentFullName: string;
  studentNumber: string;
  courseTitle: string;
  courseId: number;
  enrollmentDate: string;
  status: string;
  completedLessons: number;
  totalLessons: number;
  progressPercent: number;
  completedAt: string | null;
}

/** The teacher fields every teacher list carries, the public one included. */
export interface TeacherSummary {
  id: number;
  firstName: string;
  lastName: string;
  /** Display form of the branches, comma separated ("Matematik, Yazılım"). */
  branch: string;
  aboutMe: string | null;
  profilePictureUrl: string | null;
}

/** GET /api/teachers (TeacherDto). */
export interface Teacher extends TeacherSummary {
  teacherNumber: string;
  email: string;
  categoryIds: number[];
  createdAt: string;
  userId: number | null;
  isDeleted: boolean;
  deletedAt: string | null;
  /** Non-deleted courses the teacher gives. */
  courseCount: number;
}

/** GET /api/teachers/public: no e-mail or account data, with the courses each teacher gives. */
export interface PublicTeacher extends TeacherSummary {
  courses: { id: number; title: string; category: string }[];
}

/** GET /api/students (StudentDto). */
export interface Student {
  id: number;
  firstName: string;
  lastName: string;
  studentNumber: string;
  email: string;
  createdAt: string;
  profilePictureUrl: string | null;
  aboutMe: string | null;
  userId: number | null;
  isDeleted: boolean;
  deletedAt: string | null;
  /** Current enrollments. */
  enrollmentCount: number;
}

/** GET /api/teachingrequests (admin) and /my-requests (a teacher's own): asking to teach a course. */
export interface TeachingRequest {
  id: number;
  courseId: number;
  courseTitle: string;
  teacherId: number;
  teacherName: string;
  status: "Pending" | "Accepted" | "Rejected";
  createdAt: string;
}

/** GET /api/supportrequests (admin, paged): a help message and its answer. */
export interface SupportRequest {
  id: number;
  userId: number | null;
  name: string;
  email: string;
  phone: string | null;
  message: string;
  createdAt: string;
  isResolved: boolean;
  replyMessage: string | null;
  repliedAt: string | null;
  /** "User", "Teacher", "Admin"... or "Guest" for the public help form. */
  userRole: string;
}

/** GET /api/TeacherApplications (admin, paged): a teacher sign-up waiting for a decision. */
export interface TeacherApplication {
  id: number;
  username: string;
  fullName: string;
  email: string;
  branch: string;
  aboutMe: string;
  status: "Pending" | "Approved" | "Rejected";
  createdAt: string;
}

/** GET /api/teachers/branch-requests (admin): a teacher asking to change branches (comma-separated names). */
export interface BranchRequest {
  id: number;
  teacherId: number;
  teacherName: string;
  currentBranch: string | null;
  requestedBranch: string;
  status: "Pending" | "Approved" | "Rejected" | "Cancelled";
  createdAt: string;
  reviewedAt: string | null;
}

/** GET /api/dashboard/pending-requests (admin): what waits for a decision, per kind. */
export interface PendingCounts {
  teaching: number;
  applications: number;
  branches: number;
  support: number;
  total: number;
}

/** One lesson of GET /api/courses/{id}/lessons; `videoUrl` only for viewers with access. */
export interface Lesson {
  id: number;
  title: string;
  description: string | null;
  order: number;
  durationSeconds: number | null;
  videoUrl: string | null;
  /** The raw stored link, for the course's editors only. */
  storedVideoUrl: string | null;
}

/** GET /api/courses/{id}/lessons: the syllabus plus the viewer's access and progress. */
export interface CourseLessons {
  hasAccess: boolean;
  canEdit: boolean;
  isEnrolled: boolean;
  completedLessonIds: number[];
  progressPercent: number;
  course: {
    id: number;
    title: string;
    description: string;
    teacherName: string | null;
    imageUrl: string | null;
    price: number;
    category: string;
  };
  lessons: Lesson[];
}

/** GET /api/profile/me: the signed-in account. `teacherId` and `branch` are set for teachers only. */
export interface Profile {
  id: number;
  /** The account's role, lower case ("user", "teacher", "admin"). */
  source: string;
  username: string;
  email: string;
  firstName: string | null;
  lastName: string | null;
  aboutMe: string | null;
  profilePictureUrl: string | null;
  isProfilePublic: boolean;
  receiveEmailNotifications: boolean;
  branch: string | null;
  teacherId: number | null;
  featuredBadges: string[];
}

/** One wallet entry; amounts are signed (a purchase is negative). */
export interface WalletTransaction {
  id: number;
  amount: number;
  type: "TopUp" | "Purchase" | "Earning" | "Refund" | "EarningReversal";
  courseId: number | null;
  description: string | null;
  createdAt: string;
}

/** GET /api/wallet/me. */
export interface MyWallet {
  balance: number;
  ownedCourseIds: number[];
  refundableCourseIds: number[];
  purchases: ActivePurchase[];
  refundWindowDays: number;
  spent: number;
  earned: number;
  /** The latest 100 entries, newest first. */
  transactions: WalletTransaction[];
  /** Simulated top-up (development only). */
  topUpEnabled: boolean;
}

/** GET /api/messages/unread-count. */
export interface UnreadCounts {
  count: number;
  friendRequests: number;
}

/** GET /api/systemsettings (admin). */
export interface SystemSetting {
  settingKey: string;
  settingValue: string;
  description: string | null;
}

/** GET /api/wallet/summary (admin): sales, refunds and revenue split, by month and by course. */
export interface SalesSummary {
  sales: number;
  refunds: number;
  grossRevenue: number;
  teacherEarnings: number;
  platformRevenue: number;
  totalBalances: number;
  monthly: { year: number; month: number; revenue: number; sales: number; refunds: number }[];
  topCourses: { courseId: number; title: string; revenue: number; sales: number }[];
}

/** GET /api/dashboard/report?tz= (admin totals; months counted in the given time zone). */
export interface ReportSummary {
  students: number;
  teachers: number;
  courses: number;
  deletedStudents: number;
  deletedTeachers: number;
  deletedCourses: number;
  deletedEnrollments: number;
  newStudentsThisMonth: number;
  newStudentsLastMonth: number;
  enrollmentsLast30Days: number;
  enrollmentsPrevious30Days: number;
  monthlyEnrollments: { year: number; month: number; count: number }[];
  recentStudents: {
    id: number;
    firstName: string;
    lastName: string;
    email: string;
    createdAt: string;
    courses: string[];
    lastEnrolledAt: string | null;
  }[];
}

// public endpoint: no token needed; the list is optional on every page that asks, so a failure leaves it empty
const loadCategories = async (): Promise<Category[]> => {
  try {
    const res = await fetch(`${API_BASE}/api/categories`);
    return res.ok ? ((await res.json()) as Category[]) : [];
  } catch {
    return [];
  }
};

/** The ids of the named categories, in the given order; a name not in the list is left out. */
export const categoryIds = (list: Category[], names: string[]) =>
  names.flatMap((n) => list.find((c) => c.name === n)?.id ?? []);

/** Category names; [] on failure. */
export const fetchCategories = async () => (await loadCategories()).map((c) => c.name);

/** Category name -> its sub-categories, from the fixed taxonomy the API serves with each category. */
export const fetchSubCategories = async (): Promise<Record<string, string[]>> =>
  Object.fromEntries((await loadCategories()).map((c) => [c.name, c.subCategories]));
