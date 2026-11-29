import { expect, test, vi } from "vitest";
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import i18n from "@/i18n";
import { Route } from "../register";
import { renderPage, stubApi } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
  Link: ({ children }: { children: React.ReactNode }) => children,
}));

const label = (key: string) => screen.getByLabelText(i18n.t(key));

test("a typed 8-character e-mail code ticks the verify step", async () => {
  stubApi({ "/api/auth/send-verification-email": { expiresInSeconds: 300 } });
  renderPage(Route.options.component!);
  const user = userEvent.setup();

  await user.type(label("register.firstName"), "Ada");
  await user.type(label("register.lastName"), "Lovelace");
  await user.type(label("register.email"), "ada@example.com");
  await user.click(screen.getByRole("button", { name: i18n.t("register.sendCode") }));
  await user.type(await screen.findByLabelText(i18n.t("register.verificationCode")), "ABCDEFGH");
  await user.type(label("register.username"), "ada");
  await user.type(label("register.password"), "uzun-parola");

  expect(screen.getByText("06/06")).not.toBeNull();
});

test("a teacher applicant is told when the branch list failed to load", async () => {
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => new Response("{}", { status: 500 })),
  );
  renderPage(Route.options.component!);

  await userEvent.click(
    screen.getByRole("button", { name: new RegExp(i18n.t("register.roleTeacher")) }),
  );
  expect((await screen.findByRole("alert")).textContent).toBe(i18n.t("common.loadFailed"));
});
