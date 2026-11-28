import { test } from "node:test";
import assert from "node:assert/strict";
import { courseRelation, isTaughtBy, teacherGone } from "../src/components/courseHelpers.ts";

test("only the teacher id decides ownership, a same-named colleague's course is not mine", () => {
  assert.equal(isTaughtBy({ teacherId: 3, teacherName: "Ada Lovelace" }, 3), true);
  assert.equal(isTaughtBy({ teacherId: "3" }, 3), true);
  assert.equal(isTaughtBy({ teacherId: 9, teacherName: "Ada Lovelace" }, 3), false);
  assert.equal(isTaughtBy({ teacherName: "Ada Lovelace" }, null), false);
});

test("courseRelation: enrollment progress first, then owned, else none", () => {
  const mine = [
    { courseId: 1, progressPercent: 100 },
    { courseId: 2, progressPercent: 30 },
  ];
  assert.equal(courseRelation(1, mine, []), "completed");
  assert.equal(courseRelation("2", mine, [2]), "inProgress");
  assert.equal(courseRelation(3, mine, [3]), "owned");
  assert.equal(courseRelation(4, mine, [3]), "none");
  assert.equal(courseRelation(undefined, mine, []), "none");
});

test("a teacher is active only through courses carrying their id", () => {
  const courses = [{ teacherId: 8, teacherName: "Ali Can Demir" }, { teacherName: "Ali Can" }];
  assert.equal(
    courses.some((c) => isTaughtBy(c, 3)),
    false,
  ); // "Ali Can" (id 3) teaches nothing
  assert.equal(
    courses.some((c) => isTaughtBy(c, 8)),
    true,
  );
});

test("teacherGone: a course whose teacher is missing from the loaded list cannot be bought", () => {
  const teachers = [{ id: 3 }, { id: "4" }];
  assert.equal(teacherGone(9, teachers), true);
  assert.equal(teacherGone("3", teachers), false);
  assert.equal(teacherGone(4, teachers), false);
  // no teacher on the course, or the list has not loaded: nothing to say
  assert.equal(teacherGone(null, teachers), false);
  assert.equal(teacherGone(9, []), false);
});
