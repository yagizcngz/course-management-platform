import { expect, test, vi } from "vitest";
import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import i18n from "@/i18n";
import { Route } from "../_authenticated.verdigim-kurslar";
import { course, fakeToken, teacher, teacherRole } from "@/test/fixtures";
import { renderPage, stubApi } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
}));

// a teacher's new course: the fields are labelled, the category goes as an id and the API picks the teacher
test("a teacher creates a course through the labelled form", async () => {
  localStorage.setItem("jwt_token", fakeToken({ sub: "70", [teacherRole]: "Teacher" }));
  const api = stubApi({
    "/api/teachers/me/courses": [course({ title: "Sayısal Yöntemler" })],
    "/api/teachers": [teacher()],
    "/api/categories": [{ id: 5, name: "Matematik", description: null, subCategories: [] }],
  });
  renderPage(Route.options.component!);

  expect(await screen.findByRole("button", { name: /Sayısal Yöntemler/ })).not.toBeNull();
  await userEvent.click(screen.getByRole("button", { name: /New Course/ }));
  await userEvent.type(screen.getByLabelText("Course Name"), "Olasılık");
  await waitFor(() =>
    expect(screen.getAllByRole("option", { name: /Matematik|Math/ })).not.toHaveLength(0),
  );
  await userEvent.selectOptions(screen.getByLabelText("Category"), "Matematik");
  await userEvent.type(screen.getByLabelText("Capacity"), "20");
  await userEvent.type(screen.getByLabelText("Price (₺)"), "0");
  await userEvent.click(screen.getByRole("button", { name: "Save" }));

  await waitFor(() =>
    expect(api.mock.calls.some(([, init]) => init?.method === "POST")).toBe(true),
  );
  const [, init] = api.mock.calls.find(([, i]) => i?.method === "POST")!;
  const body = JSON.parse(String(init!.body));
  expect(body).toMatchObject({ title: "Olasılık", categoryId: 5, maxCapacity: 20, price: 0 });
  expect(body).not.toHaveProperty("teacherId");
});

// the requests list said "no teaching requests" while it was still loading
test("the teaching requests say loading until they arrive", async () => {
  localStorage.setItem("jwt_token", fakeToken({ sub: "70", [teacherRole]: "Teacher" }));
  const answered = stubApi({ "/api/teachers/me/courses": [] });
  vi.stubGlobal(
    "fetch",
    vi.fn((url: string, init?: RequestInit) =>
      url.includes("/api/teachingrequests/my-requests")
        ? new Promise(() => {})
        : answered(url, init),
    ),
  );
  renderPage(Route.options.component!);

  const section = (await screen.findByText(i18n.t("courses.myTeachingRequests"))).parentElement!;
  await waitFor(() => expect(section.textContent).toContain(i18n.t("common.loading")));
  expect(section.textContent).not.toContain(i18n.t("courses.noTeachingRequests"));
});
