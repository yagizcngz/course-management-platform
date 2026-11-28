import { test } from "node:test";
import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";

// Static guards for user-visible text that must go through the locale files.
const read = (path: string) => readFileSync(new URL(`../src/${path}`, import.meta.url), "utf8");

test("forum like and delete failures have their own messages", () => {
  const page = read("routes/topluluk.tsx");
  const like = page.slice(page.indexOf("const like = async"), page.indexOf("const remove = async"));
  const remove = page.slice(page.indexOf("const remove = async"), page.indexOf("else load();"));
  assert.ok(like.includes("community.likeFailed") && !like.includes("community.postFailed"));
  assert.ok(remove.includes("community.deleteFailed") && !remove.includes("community.postFailed"));
});

const srcDir = new URL("../src/", import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, "$1");
const sources = (dir: string): string[] =>
  readdirSync(dir, { withFileTypes: true }).flatMap((e) =>
    e.isDirectory()
      ? sources(join(dir, e.name))
      : /\.tsx?$/.test(e.name)
        ? [join(dir, e.name)]
        : [],
  );
const offenders = (re: RegExp, skip: RegExp = /$^/) =>
  sources(srcDir)
    .filter((f) => !skip.test(f))
    .flatMap((f) => (readFileSync(f, "utf8").match(re) ?? []).map((m) => `${f}: ${m.trim()}`));

// a fallback hides a missing key and shows Turkish in the English UI
test("t() calls pass no fallback text", () => {
  assert.deepEqual(offenders(/\bt\(\s*"[\w.]+"\s*,\s*["'`][^]*?\)/g), []);
  assert.deepEqual(offenders(/readError\([^,()]+,\s*["'`]/g), []);
  assert.deepEqual(offenders(/defaultValue:\s*["'`][^"'`]*[çğıöşüÇĞİÖŞÜ]/g), []);
});

test("no Turkish JSX text outside the locale files", () => {
  // CategoryMotif draws decorative Turkish words on purpose
  const jsxText = /^[ \t]*[^<>{}=/*"'`\n]*[çğıöşüÇĞİÖŞÜ][^<>{}="'`\n]*$/gm;
  assert.deepEqual(offenders(jsxText, /CategoryMotif|[\\/](ui|stashed)[\\/]|\.ts$/), []);
});

test("dialog and sheet close buttons have a translated screen-reader label", () => {
  for (const file of ["components/ui/dialog.tsx", "components/ui/sheet.tsx"]) {
    const ui = read(file);
    assert.ok(!/>\s*Close\s*</.test(ui) && ui.includes('i18nKey="common.close"'), file);
  }
});

test("page titles come from the locale files and follow a language switch", () => {
  assert.deepEqual(
    offenders(
      /\btitle:\s*["'`][^"'`]*["'`]/g,
      /[\\/](ui|stashed|components|lib|demo|test|-tests)[\\/]/,
    ),
    [],
  );
  const root = read("routes/__root.tsx");
  assert.ok(/on\("languageChanged", \w+\)/.test(root) && root.includes("router.invalidate()"));
});

test("the server error page speaks Turkish as well as English", async () => {
  const { renderErrorPage } = await import("../src/lib/error-page.ts");
  const html = renderErrorPage();
  for (const text of ["Sayfa yüklenemedi", "Tekrar dene", "Ana sayfa", "This page didn't load"])
    assert.ok(html.includes(text), text);
});
