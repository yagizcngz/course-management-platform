import { expect, test } from "vitest";
import { authHeaders, clearSession, uploadHeaders } from "./auth";

test("signing out removes every account key", () => {
  for (const key of ["jwt_token", "username", "user_profile"]) localStorage.setItem(key, "x");
  localStorage.setItem("theme", "dark");
  clearSession();
  expect(Object.keys(localStorage)).toEqual(["theme"]);
});

test("without a token no Authorization header is sent", () => {
  expect(authHeaders()).not.toHaveProperty("Authorization");
  expect(uploadHeaders()).toEqual({});
  localStorage.setItem("jwt_token", "abc");
  expect(uploadHeaders()).toEqual({ Authorization: "Bearer abc" });
});
