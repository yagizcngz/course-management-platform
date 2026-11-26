import { test } from "node:test";
import assert from "node:assert/strict";
import { keepsSignupCode, loginFailureKey } from "../src/lib/loginError.ts";

test("only a 401 means wrong credentials; rate limits and server errors say so", () => {
  assert.equal(loginFailureKey(401), "login.invalidCredentials");
  assert.equal(loginFailureKey(429), "login.tooManyRequests");
  assert.equal(loginFailureKey(500), "backendErrors.unexpected");
  assert.equal(loginFailureKey(502), "backendErrors.unexpected");
});

test("register says the code is still valid only when the failure was not about the code", () => {
  assert.equal(keepsSignupCode(400, '"Bu kullanıcı adı zaten alınmış."'), true);
  assert.equal(keepsSignupCode(400, "Geçersiz veya süresi dolmuş doğrulama kodu."), false);
  assert.equal(
    keepsSignupCode(400, "Çok fazla hatalı kod denemesi. Kodun süresi dolunca yeni kod isteyin."),
    false,
  );
  assert.equal(keepsSignupCode(429, ""), false);
});
