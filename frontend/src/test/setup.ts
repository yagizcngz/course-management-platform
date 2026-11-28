import { afterEach } from "vitest";
import { cleanup } from "@testing-library/react";
import i18n from "@/i18n";

// the real locale files, in English, so tests read the same text a visitor does
await i18n.changeLanguage("en");

afterEach(() => {
  cleanup();
  localStorage.clear();
});
