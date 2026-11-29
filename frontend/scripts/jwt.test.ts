import { test } from "node:test";
import assert from "node:assert/strict";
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
