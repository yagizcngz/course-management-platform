import type { Course, Teacher } from "@/lib/api";

/** An unsigned token with the claims the app reads (lib/auth, lib/jwt). */
export const fakeToken = (claims: Record<string, unknown>) =>
  `x.${btoa(JSON.stringify({ exp: Date.now() / 1000 + 3600, ...claims }))}.x`;

export const teacherRole = "http://schemas.microsoft.com/ws/2008/06/identity/claims/role";

export const course = (over: Partial<Course> = {}): Course => ({
  id: 1,
  title: "Kalkülüs",
  description: "Limit, türev, integral.",
  categoryId: 1,
  category: "Matematik",
  subCategory: null,
  topic: null,
  level: null,
  language: "tr",
  subtitleLanguages: null,
  price: 0,
  maxCapacity: 30,
  imageUrl: null,
  teacherName: "Ada Lovelace",
  teacherId: 7,
  isFeatured: false,
  createdAt: "2026-11-01T00:00:00Z",
  deletedAt: null,
  ...over,
});

export const teacher = (over: Partial<Teacher> = {}): Teacher => ({
  id: 7,
  firstName: "Ada",
  lastName: "Lovelace",
  branch: "Matematik",
  aboutMe: null,
  profilePictureUrl: null,
  teacherNumber: "T-7",
  email: "ada@example.com",
  categoryIds: [1],
  createdAt: "2026-11-01T00:00:00Z",
  userId: 70,
  isDeleted: false,
  deletedAt: null,
  courseCount: 1,
  ...over,
});
