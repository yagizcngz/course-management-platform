import { test } from "node:test";
import assert from "node:assert/strict";
import { errorBodyMessage } from "../src/lib/errorBody.ts";

test("a ProblemDetails message is read from detail, a validation error from errors", () => {
  const problem = {
    type: "about:blank",
    title: "Bad Request",
    status: 400,
    detail: "Kurs bulunamadı.",
  };
  assert.equal(errorBodyMessage(JSON.stringify(problem)), "Kurs bulunamadı.");
  const validation = {
    title: "One or more validation errors occurred.",
    status: 400,
    errors: { Title: ["Kurs adı boş olamaz."] },
  };
  assert.equal(errorBodyMessage(JSON.stringify(validation)), "Kurs adı boş olamaz.");
});

test("a bare ProblemDetails has no message, so the caller's fallback wins", () => {
  assert.equal(errorBodyMessage(JSON.stringify({ title: "Not Found", status: 404 })), "");
});

test("plain text and { message } bodies still work", () => {
  assert.equal(errorBodyMessage(" Yetersiz bakiye. "), "Yetersiz bakiye.");
  assert.equal(errorBodyMessage(JSON.stringify({ message: "x" })), "x");
  assert.equal(errorBodyMessage(""), "");
});
