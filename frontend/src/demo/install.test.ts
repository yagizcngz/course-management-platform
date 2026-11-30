import { afterEach, expect, test, vi } from "vitest";
import { getToken } from "@/lib/auth";
import { fakeToken } from "@/test/fixtures";

afterEach(() => {
  vi.unstubAllEnvs();
  vi.resetModules();
});

const openDemoAt = async (path: string) => {
  localStorage.setItem("jwt_token", fakeToken({ sub: "5" }));
  window.history.replaceState({}, "", path);
  vi.stubEnv("VITE_DEMO", "true");
  await import("./install");
};

// a sign-in left by an earlier ?demo= link sent the plain demo link straight to the dashboard
test("the plain demo link starts signed out on the home page", async () => {
  await openDemoAt("/");
  expect(getToken()).toBeNull();
});

test("a page deeper in the demo keeps the sign-in", async () => {
  await openDemoAt("/katalog");
  expect(getToken()).not.toBeNull();
});
