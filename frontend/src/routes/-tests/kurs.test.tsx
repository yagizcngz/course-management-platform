import { beforeEach, expect, test, vi } from "vitest";
import { screen } from "@testing-library/react";
import i18n from "@/i18n";
import { Route } from "../_authenticated.kurs.$id";
import { fakeToken, teacherRole } from "@/test/fixtures";
import { renderPage, stubApi } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
  Link: ({ children }: { children: React.ReactNode }) => children,
}));

// the page reads the course id through its route; outside a router the test gives it here
beforeEach(() => {
  vi.spyOn(Route, "useParams").mockImplementation((() => ({ id: "1" })) as typeof Route.useParams);
  localStorage.setItem("jwt_token", fakeToken({ sub: "70", [teacherRole]: "Teacher" }));
});

const lesson = (id: number, title: string) => ({
  id,
  title,
  description: null,
  order: id,
  durationSeconds: null,
  videoUrl: null,
  storedVideoUrl: null,
});

const lessons = {
  hasAccess: true,
  canEdit: true,
  isEnrolled: false,
  completedLessonIds: [],
  progressPercent: 0,
  course: {
    id: 1,
    title: "Kalkülüs",
    description: "",
    teacherName: "Ada Lovelace",
    imageUrl: null,
    price: 0,
    category: "Matematik",
  },
  lessons: [lesson(1, "Limit"), lesson(2, "Türev")],
};

test("the open lesson is marked current and each delete button names its lesson", async () => {
  stubApi({
    "/api/courses/1/lessons": lessons,
    "/api/wallet/me": { balance: 0, ownedCourseIds: [], purchases: [], refundWindowDays: 7 },
  });
  renderPage(Route.options.component!);

  const first = await screen.findByRole("button", { name: /^1\s?Limit$/ });
  expect(first.getAttribute("aria-current")).toBe("true");
  expect(
    screen.getByRole("button", { name: /^2\s?Türev$/ }).getAttribute("aria-current"),
  ).toBeNull();
  expect(screen.getByRole("button", { name: `${i18n.t("lessons.delete")}: Türev` })).not.toBeNull();
});
