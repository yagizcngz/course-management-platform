import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { roleLabel } from "../src/lib/community.ts";

const t = ((key: string) => key) as Parameters<typeof roleLabel>[1];

test("every admin role, SuperAdmin included, gets the admin label", () => {
  assert.equal(roleLabel("SuperAdmin", t), "profile.roles.admin");
  assert.equal(roleLabel("Admin", t), "profile.roles.admin");
  assert.equal(roleLabel("Teacher", t), "profile.roles.teacher");
  assert.equal(roleLabel("User", t), "profile.roles.student");
});

// the sidebar and profile page had their own copies that showed a SuperAdmin as "SuperAdmin" / "SUPERADMIN"
test("the sidebar and profile page use the shared role label", () => {
  for (const file of ["components/AppSidebar.tsx", "routes/_authenticated.profil.tsx"]) {
    const src = readFileSync(new URL(`../src/${file}`, import.meta.url), "utf8");
    assert.ok(src.includes("roleLabel(") && !src.includes("translateRole"), file);
  }
});
