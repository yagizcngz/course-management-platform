import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { isTokenExpired, parseJwt } from "../src/lib/jwt.ts";

const token = (payload: object) =>
  `x.${Buffer.from(JSON.stringify(payload)).toString("base64url")}.y`;
const now = Date.UTC(2026, 10, 26);

test("a token is expired once its exp has passed or when it cannot be read", () => {
  assert.equal(isTokenExpired(token({ exp: now / 1000 + 60 }), now), false);
  assert.equal(isTokenExpired(token({ exp: now / 1000 - 60 }), now), true);
  assert.equal(isTokenExpired(token({ sub: "1" }), now), true);
  assert.equal(isTokenExpired("garbage", now), true);
  assert.equal(parseJwt(token({ name: "Ayşe" })).name, "Ayşe");
});

// the landing page used to send any stored token to /dashboard, and the guard then bounced an expired one to /login
test("the landing page only redirects a token that has not expired", () => {
  const landing = readFileSync(new URL("../src/routes/index.tsx", import.meta.url), "utf8");
  assert.match(landing, /token && !isTokenExpired\(token\)/);
});
