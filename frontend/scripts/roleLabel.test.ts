import { test } from "node:test";
import assert from "node:assert/strict";
import { roleLabel } from "../src/lib/community.ts";

const t = ((key: string) => key) as Parameters<typeof roleLabel>[1];

test("every admin role, SuperAdmin included, gets the admin label", () => {
  assert.equal(roleLabel("SuperAdmin", t), "profile.roles.admin");
  assert.equal(roleLabel("Admin", t), "profile.roles.admin");
  assert.equal(roleLabel("Teacher", t), "profile.roles.teacher");
  assert.equal(roleLabel("User", t), "profile.roles.student");
});
