import { beforeEach, expect, test, vi } from "vitest";
import { screen } from "@testing-library/react";
import i18n from "@/i18n";
import { Route } from "../_authenticated.kurslarim";
import { course, fakeToken, teacherRole } from "@/test/fixtures";
import { renderPage, stubApi } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
  Link: ({ children }: { children: React.ReactNode }) => children,
}));

beforeEach(() => localStorage.setItem("jwt_token", fakeToken({ sub: "1", [teacherRole]: "User" })));

const enrollment = {
  id: 9,
  studentId: 1,
  studentFullName: "",
  studentNumber: "",
  courseTitle: "Zeta Atölyesi",
  courseId: 1,
  enrollmentDate: "2026-11-01T00:00:00Z",
  status: "Active",
  completedLessons: 1,
  totalLessons: 4,
  progressPercent: 25,
  completedAt: null,
};

test("an enrolled course shows its progress on a card with its title outside any button", async () => {
  stubApi({
    "/api/enrollments/my-courses": [enrollment],
    "/api/courses": [course({ title: "Zeta Atölyesi" })],
  });
  const { container } = renderPage(Route.options.component!);

  expect(await screen.findByRole("heading", { name: "Zeta Atölyesi" })).not.toBeNull();
  expect(screen.getByText(i18n.t("myCourses.lessonsDone", { done: 1, total: 4 }))).not.toBeNull();
  expect(container.querySelectorAll("button h3")).toHaveLength(0);
});

test("a failed enrollment load says so instead of 'no courses yet'", async () => {
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string) =>
      url.includes("/api/enrollments/my-courses")
        ? new Response("{}", { status: 500 })
        : new Response("[]", { status: 200 }),
    ),
  );
  renderPage(Route.options.component!);

  expect((await screen.findByRole("alert")).textContent).toBe(i18n.t("common.loadFailed"));
  expect(screen.queryByText(i18n.t("dashboard.noMyCourses"))).toBeNull();
});
