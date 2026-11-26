import { test } from "node:test";
import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";

// Hand-built overlays had no dialog role, focus trap or Escape; modals must go through Modal / ui dialogs.
const src = new URL("../src/", import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, "$1");
const files = (dir: string): string[] =>
  readdirSync(dir, { withFileTypes: true }).flatMap((e) =>
    e.isDirectory() ? files(join(dir, e.name)) : /\.tsx$/.test(e.name) ? [join(dir, e.name)] : [],
  );

test("no hand-built full-screen overlays outside the dialog components", () => {
  const offenders = files(src).filter(
    (f) =>
      !f.includes(join("components", "ui")) &&
      !f.endsWith(join("components", "Modal.tsx")) &&
      /fixed inset-0/.test(readFileSync(f, "utf8")),
  );
  assert.deepEqual(offenders, []);
});
