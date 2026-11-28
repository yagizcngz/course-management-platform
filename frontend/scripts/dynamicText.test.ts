import { test } from "node:test";
import assert from "node:assert/strict";
import i18n from "i18next";
import { dynamicLabel } from "../src/lib/dynamicText.ts";

await i18n.init({
  lng: "en",
  resources: {
    en: { translation: { dynamic: { categories: { Matematik: "Mathematics" } } } },
  },
});

test("a stored value with a locale entry reads in the current language", () => {
  assert.equal(dynamicLabel("categories", "Matematik"), "Mathematics");
});

test("a value without an entry stays as stored, or takes the given fallback", () => {
  assert.equal(dynamicLabel("categories", "Felsefe"), "Felsefe");
  assert.equal(dynamicLabel("courseDescriptions" as never, "Matematik"), "Matematik");
  assert.equal(dynamicLabel("descriptions", "Kalkülüs", "stored text"), "stored text");
});
