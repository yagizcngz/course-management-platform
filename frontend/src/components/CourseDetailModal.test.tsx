import { beforeEach, describe, expect, test, vi } from "vitest";
import { render, screen } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { CourseDetailModal } from "./CourseDetailModal";
import { course, fakeToken, teacher, teacherRole } from "@/test/fixtures";

vi.mock("@tanstack/react-router", () => ({ useNavigate: () => vi.fn() }));

// course 1 has 12 students; its own enrollment list holds one named row
const answers: Record<string, unknown> = {
  "/api/courses/stats": [{ courseId: 1, students: 12, ratingAverage: 0, ratingCount: 0 }],
  "/api/enrollments?courseId=1&page=1&pageSize=100": [
    { id: 5, courseId: 1, studentFullName: "Grace Hopper" },
  ],
};
const fetchMock = vi.fn(async (url: string) => {
  const path = url.replace(/^https?:\/\/[^/]+/, "");
  return new Response(JSON.stringify(answers[path] ?? []), { status: 200 });
});

beforeEach(() => {
  fetchMock.mockClear();
  vi.stubGlobal("fetch", fetchMock);
});

const signInAs = (sub: number, name: string) =>
  localStorage.setItem(
    "jwt_token",
    fakeToken({ sub: String(sub), name, [teacherRole]: "Teacher" }),
  );

const renderModal = (teachers = [teacher()]) =>
  render(
    <QueryClientProvider client={new QueryClient()}>
      <CourseDetailModal
        course={course()}
        onClose={() => {}}
        teachers={teachers}
        categories={["Matematik"]}
        onSaved={() => {}}
      />
    </QueryClientProvider>,
  );

describe("CourseDetailModal edit button", () => {
  test("the course's own teacher can edit it", () => {
    signInAs(70, "Ada Lovelace");
    renderModal();
    expect(screen.queryByRole("button", { name: "Edit Course" })).not.toBeNull();
  });

  test("another teacher with the same name cannot", () => {
    // a namesake with their own account (id 71) used to match by name
    signInAs(71, "Ada Lovelace");
    renderModal([teacher(), teacher({ id: 8, userId: 71 })]);
    expect(screen.queryByRole("button", { name: "Edit Course" })).toBeNull();
  });
});

describe("CourseDetailModal participants", () => {
  test("a guest sees the head count from the course stats", async () => {
    renderModal();
    expect(await screen.findByText("12/30 Participants")).not.toBeNull();
    expect(fetchMock.mock.calls.some(([url]) => url.includes("/api/enrollments"))).toBe(false);
  });

  test("the course's teacher sees the names from that course's own list", async () => {
    signInAs(70, "Ada Lovelace");
    renderModal();
    expect(await screen.findByText("Grace Hopper")).not.toBeNull();
    expect(fetchMock.mock.calls.map(([url]) => url)).toContainEqual(
      expect.stringMatching(/\/api\/enrollments\?courseId=1&page=1&pageSize=100$/),
    );
  });
});
