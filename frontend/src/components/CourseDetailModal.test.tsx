import { beforeEach, describe, expect, test, vi } from "vitest";
import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import i18n from "@/i18n";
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

// a failed query shows its error at once instead of after three retries
const noRetry = () => new QueryClient({ defaultOptions: { queries: { retry: false } } });

const signInAs = (sub: number, name: string) =>
  localStorage.setItem(
    "jwt_token",
    fakeToken({ sub: String(sub), name, [teacherRole]: "Teacher" }),
  );

const renderModal = (teachers = [teacher()]) =>
  render(
    <QueryClientProvider client={noRetry()}>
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

describe("CourseDetailModal accessibility and failures", () => {
  test("a syllabus that fails to load says so instead of showing no lessons", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn(async (url: string) =>
        url.includes("/lessons")
          ? new Response("{}", { status: 500 })
          : new Response("[]", { status: 200 }),
      ),
    );
    renderModal();
    expect((await screen.findByRole("alert")).textContent).toBe(i18n.t("common.loadFailed"));
    expect(screen.queryByText(i18n.t("lessons.empty"))).toBeNull();
  });

  test("every edit field is named by its label", async () => {
    signInAs(70, "Ada Lovelace");
    renderModal();
    await userEvent.click(screen.getByRole("button", { name: "Edit Course" }));
    for (const key of [
      "courseName",
      "category",
      "instructor",
      "capacity",
      "price",
      "courseContent",
    ])
      expect(screen.getByLabelText(i18n.t(`courseModal.${key}`))).not.toBeNull();
  });

  test("an enrolled student's leave menu has a name", () => {
    render(
      <QueryClientProvider client={noRetry()}>
        <CourseDetailModal
          course={course()}
          onClose={() => {}}
          teachers={[teacher()]}
          categories={["Matematik"]}
          onSaved={() => {}}
          relation="inProgress"
          onLeave={() => {}}
        />
      </QueryClientProvider>,
    );
    expect(screen.getByRole("button", { name: i18n.t("courseModal.moreActions") })).not.toBeNull();
  });
});
