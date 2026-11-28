import { test } from "node:test";
import assert from "node:assert/strict";
import {
  RIB_GAP,
  RIB_UP,
  RIB_W,
  SEG,
  SHEET,
  W,
} from "../src/components/effects/three/bookGeometry.ts";

test("the bookmark ribbon lies on its sheet's first segment, under the next sheet", () => {
  assert.ok(RIB_GAP + RIB_W < W / SEG);
  assert.ok(RIB_UP < SHEET);
});
