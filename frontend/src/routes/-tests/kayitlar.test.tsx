import { expect, test, vi } from "vitest";
import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Route } from "../_authenticated.kayitlar";
import { course, fakeToken, teacherRole } from "@/test/fixtures";
import { calledPaths, renderPage, stubApi } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
}));

const enrollment = (id: number, studentFullName: string) => ({
  id,
  studentId: id,
  studentFullName,
  studentNumber: `N${id}`,
  courseTitle: "Kalkülüs",
  courseId: 1,
  enrollmentDate: "2026-11-01T00:00:00Z",
  status: "Active",
  completedLessons: 0,
  totalLessons: 0,
  progressPercent: 0,
  completedAt: null,
});

test("enrollments page, search on the server and pick a student by search", async () => {
  localStorage.setItem("jwt_token", fakeToken({ sub: "1", [teacherRole]: "Admin" }));
  const api = stubApi(
    {
      "/api/enrollments?page=1&pageSize=20": [enrollment(1, "Ada Lovelace")],
      "/api/enrollments?q=Grace&page=1&pageSize=20": [enrollment(2, "Grace Hopper")],
      "/api/courses": [course()],
      "/api/students?q=Grace&page=1&pageSize=20": [
        { id: 42, firstName: "Grace", lastName: "Hopper", studentNumber: "N42" },
      ],
    },
    { "/api/enrollments?page=1&pageSize=20": 21 },
  );
  renderPage(Route.options.component!);
  const user = userEvent.setup();

  expect(await screen.findByText("Page 1 of 2")).not.toBeNull();
  await user.type(screen.getByRole("textbox"), "Grace");
  expect(await screen.findByText("Grace Hopper")).not.toBeNull();

  // the form's student field searches the paged student list instead of loading every student
  await user.click(screen.getByRole("button", { name: "New Enrollment" }));
  await user.type(screen.getByPlaceholderText("Search by name or number"), "Grace");
  const select = screen.getByRole("combobox", { name: "Student" });
  await waitFor(() => expect(select.textContent).toContain("Grace Hopper (N42)"));
  await user.selectOptions(select, "42");
  expect((select as HTMLSelectElement).value).toBe("42");
  expect(calledPaths(api)).not.toContain("/api/students");
});
