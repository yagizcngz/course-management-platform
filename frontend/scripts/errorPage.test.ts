import { test } from "node:test";
import assert from "node:assert/strict";

test("the server error page speaks Turkish as well as English", async () => {
  const { renderErrorPage } = await import("../src/lib/error-page.ts");
  const html = renderErrorPage();
  for (const text of ["Sayfa yüklenemedi", "Tekrar dene", "Ana sayfa", "This page didn't load"])
    assert.ok(html.includes(text), text);
});
