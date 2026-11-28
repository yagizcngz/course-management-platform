import { describe, expect, test, vi } from "vitest";
import { render, screen } from "@testing-library/react";
import { Route as StudentsRoute } from "../_authenticated.ogrenciler";
import { Route as TeachersRoute } from "../_authenticated.ogretmenler";
import { fakeToken, teacher, teacherRole } from "@/test/fixtures";
import { calledPaths, stubApi } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
}));

const signInAsAdmin = () =>
  localStorage.setItem("jwt_token", fakeToken({ sub: "1", [teacherRole]: "Admin" }));

const student = (id: number, firstName: string, enrollmentCount: number) => ({
  id,
  firstName,
  lastName: "Test",
  studentNumber: String(id),
  email: `${firstName}@test`,
  createdAt: "2026-11-01T00:00:00Z",
  profilePictureUrl: null,
  aboutMe: null,
  userId: null,
  isDeleted: false,
  deletedAt: null,
  enrollmentCount,
});

// the status column reads the row's own count; neither page downloads enrollments or courses
describe("admin people lists", () => {
  test("a student is active while enrolled somewhere", async () => {
    signInAsAdmin();
    const api = stubApi({ "/api/students": [student(1, "Busy", 2), student(2, "Idle", 0)] });
    const Page = StudentsRoute.options.component!;
    render(<Page />);

    const busy = (await screen.findByText("Busy Test")).closest("tr")!;
    const idle = screen.getByText("Idle Test").closest("tr")!;
    expect(busy.textContent).not.toContain("INACTIVE");
    expect(idle.textContent).toContain("INACTIVE");
    expect(calledPaths(api).some((p) => p.startsWith("/api/enrollments"))).toBe(false);
  });

  test("a teacher is active while giving a course", async () => {
    signInAsAdmin();
    const api = stubApi({
      "/api/teachers": [
        teacher({ id: 1, firstName: "Busy", lastName: "Test", courseCount: 3 }),
        teacher({ id: 2, firstName: "Idle", lastName: "Test", courseCount: 0 }),
      ],
    });
    const Page = TeachersRoute.options.component!;
    render(<Page />);

    const busy = (await screen.findByText("Busy Test")).closest("tr")!;
    const idle = screen.getByText("Idle Test").closest("tr")!;
    expect(busy.textContent).not.toContain("INACTIVE");
    expect(idle.textContent).toContain("INACTIVE");
    expect(calledPaths(api).some((p) => p.startsWith("/api/courses"))).toBe(false);
  });
});
