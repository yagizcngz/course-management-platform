import { test } from "node:test";
import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";

// hand-built `Bearer ${token}` headers sent "Bearer null" without a token; only lib/auth.ts builds them
const src = new URL("../src/", import.meta.url).pathname.replace(/^\/(\w:)/, "$1");

test("auth headers come from lib/auth.ts", () => {
  const bad = (readdirSync(src, { recursive: true }) as string[])
    .filter((f) => /\.tsx?$/.test(f) && f !== join("lib", "auth.ts") && !f.startsWith("demo"))
    .filter((f) => readFileSync(join(src, f), "utf8").includes("Bearer"));
  assert.deepEqual(bad, []);
});
