import { describe, expect, test, vi } from "vitest";
import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Route as StudentsRoute } from "../_authenticated.ogrenciler";
import { Route as TeachersRoute } from "../_authenticated.ogretmenler";
import { fakeToken, teacher, teacherRole } from "@/test/fixtures";
import { calledPaths, renderPage, stubApi } from "@/test/routes";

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
    const api = stubApi({
      "/api/students?page=1&pageSize=20": [student(1, "Busy", 2), student(2, "Idle", 0)],
    });
    renderPage(StudentsRoute.options.component!);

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
    renderPage(TeachersRoute.options.component!);

    const busy = (await screen.findByText("Busy Test")).closest("tr")!;
    const idle = screen.getByText("Idle Test").closest("tr")!;
    expect(busy.textContent).not.toContain("INACTIVE");
    expect(idle.textContent).toContain("INACTIVE");
    expect(calledPaths(api).some((p) => p.startsWith("/api/courses"))).toBe(false);
  });

  test("students are searched and paged on the server", async () => {
    signInAsAdmin();
    const first = Array.from({ length: 20 }, (_, i) => student(i + 1, `Ad${i + 1}`, 0));
    const api = stubApi(
      {
        "/api/students?page=1&pageSize=20": first,
        "/api/students?page=2&pageSize=20": [student(21, "Last", 0)],
        "/api/students?q=Last&page=1&pageSize=20": [student(21, "Last", 0)],
      },
      {
        "/api/students?page=1&pageSize=20": 21,
        "/api/students?page=2&pageSize=20": 21,
        "/api/students?q=Last&page=1&pageSize=20": 1,
      },
    );
    renderPage(StudentsRoute.options.component!);
    const user = userEvent.setup();

    expect(await screen.findByText("Page 1 of 2")).not.toBeNull();
    await user.click(screen.getByRole("button", { name: "Next" }));
    expect(await screen.findByText("Last Test")).not.toBeNull();

    await user.type(screen.getByRole("textbox"), "Last");
    await waitFor(() =>
      expect(calledPaths(api)).toContain("/api/students?q=Last&page=1&pageSize=20"),
    );
    expect(await screen.findByText("Total 1 students")).not.toBeNull();
  });
});

const bodyOf = (api: ReturnType<typeof stubApi>, method: string, path: string) => {
  const call = api.mock.calls.find(([url, init]) => url.endsWith(path) && init?.method === method);
  return call && JSON.parse(String(call[1]!.body));
};

describe("admin people directory", () => {
  test("rows are selected by name and bulk delete sends their ids", async () => {
    signInAsAdmin();
    const api = stubApi({
      "/api/teachers": [
        teacher({ id: 1, firstName: "Busy", lastName: "Test" }),
        teacher({ id: 2, firstName: "Idle", lastName: "Test" }),
      ],
    });
    renderPage(TeachersRoute.options.component!);
    const user = userEvent.setup();

    await user.click(await screen.findByRole("button", { name: "Edit Teachers" }));
    await user.click(screen.getByRole("checkbox", { name: "Select Busy Test" }));
    await user.click(screen.getByRole("checkbox", { name: "Select Idle Test" }));
    await user.click(screen.getByRole("button", { name: "Delete Selected (2)" }));
    await user.click(screen.getByRole("button", { name: "Yes, Delete" }));

    await waitFor(() => expect(bodyOf(api, "POST", "/api/teachers/bulk-delete")).toEqual([1, 2]));
  });

  test("the profile opens from a button and its fields are labelled", async () => {
    signInAsAdmin();
    stubApi({
      "/api/students?page=1&pageSize=20": [student(1, "Busy", 2)],
    });
    renderPage(StudentsRoute.options.component!);
    const user = userEvent.setup();

    await user.click(await screen.findByRole("button", { name: /Busy Test/ }));
    await user.click(await screen.findByRole("button", { name: "Edit" }));
    expect((screen.getByLabelText("First Name") as HTMLInputElement).value).toBe("Busy");
    expect(screen.getByLabelText("Email")).not.toBeNull();
  });

  test("saving a teacher sends the category ids", async () => {
    signInAsAdmin();
    const api = stubApi({
      "/api/teachers": [teacher({ id: 1, firstName: "Busy", lastName: "Test", branch: "Fizik" })],
      "/api/categories": [
        { id: 4, name: "Matematik", description: null, subCategories: [] },
        { id: 9, name: "Fizik", description: null, subCategories: [] },
      ],
    });
    renderPage(TeachersRoute.options.component!);
    const user = userEvent.setup();

    await user.click(await screen.findByRole("button", { name: /Busy Test/ }));
    await user.click(await screen.findByRole("button", { name: "Edit" }));
    await user.click(await screen.findByRole("checkbox", { name: "Mathematics" }));
    await user.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() =>
      expect(bodyOf(api, "PUT", "/api/teachers/1")).toMatchObject({
        firstName: "Busy",
        categoryIds: [9, 4],
      }),
    );
  });
});
