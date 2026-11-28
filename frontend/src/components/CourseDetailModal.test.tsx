import { beforeEach, describe, expect, test, vi } from "vitest";
import { render, screen } from "@testing-library/react";
import { CourseDetailModal } from "./CourseDetailModal";
import { course, fakeToken, teacher, teacherRole } from "@/test/fixtures";

vi.mock("@tanstack/react-router", () => ({ useNavigate: () => vi.fn() }));

beforeEach(() => {
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => new Response("[]", { status: 200 })),
  );
});

const signInAs = (sub: number, name: string) =>
  localStorage.setItem(
    "jwt_token",
    fakeToken({ sub: String(sub), name, [teacherRole]: "Teacher" }),
  );

const renderModal = (teachers = [teacher()]) =>
  render(
    <CourseDetailModal
      course={course()}
      onClose={() => {}}
      enrollments={[]}
      teachers={teachers}
      categories={["Matematik"]}
      onSaved={() => {}}
    />,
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
