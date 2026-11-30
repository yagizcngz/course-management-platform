import js from "@eslint/js";
import eslintPluginPrettier from "eslint-plugin-prettier/recommended";
import globals from "globals";
import reactHooks from "eslint-plugin-react-hooks";
import reactRefresh from "eslint-plugin-react-refresh";
import tseslint from "typescript-eslint";
import { defineConfig } from "eslint/config";

// Repo rules that used to be regex tests over the source files (scripts/*.test.ts).
const overlay = {
  selector: "Literal[value=/fixed inset-0/], TemplateElement[value.raw=/fixed inset-0/]",
  message:
    "Build overlays with Modal or the ui dialogs: they bring the dialog role, focus trap and Escape.",
};
const bearer = {
  selector: "Literal[value=/Bearer/], TemplateElement[value.raw=/Bearer/]",
  message:
    "Auth headers come from lib/auth (authHeaders, uploadHeaders): a hand-built one sent 'Bearer null'.",
};
const token = {
  selector:
    "CallExpression[callee.property.name=/^(getItem|removeItem)$/][arguments.0.value='jwt_token']",
  message: "Read the token with getToken() and end the session with clearSession() (lib/auth).",
};
const fallback = {
  selector:
    "CallExpression:matches([callee.name='t'], [callee.property.name='t'])[arguments.0.type='Literal'][arguments.1.type=/^(Literal|TemplateLiteral)$/]",
  // a computed key (dynamic.*) may fall back to "" when the catalogue has no entry for it
  message:
    "Pass no fallback text to t(): it hides a missing key and shows Turkish in the English UI.",
};
const errorFallback = {
  selector:
    "CallExpression[callee.name='readError'][arguments.1.type=/^(Literal|TemplateLiteral)$/]",
  message: 'Give readError a translated fallback: t("...").',
};
const turkishDefault = {
  selector: "Property[key.name='defaultValue'][value.value=/[çğıöşüÇĞİÖŞÜ]/]",
  message: "Put the text in the locale files instead of a Turkish defaultValue.",
};
const turkishJsx = {
  selector: "JSXText[value=/[çğıöşüÇĞİÖŞÜ]/]",
  message: "Put user-visible text in src/locales (en.json and tr.json) and render it with t().",
};
const literalTitle = {
  selector:
    "Property[key.name='title']:matches([value.type='Literal'], [value.type='TemplateLiteral'][value.expressions.length=0])",
  message: "Page titles come from i18n.t() so they follow a language switch.",
};
const literalDescription = {
  selector:
    "ObjectExpression:has(Property[value.value=/description$/]) > Property[key.name='content'][value.type='Literal']",
  message:
    "Page descriptions come from i18n.t() (pageDescriptions) so they follow a language switch.",
};
const i18nText = [fallback, errorFallback, turkishDefault];
const restrict = (...rules) => ({ "no-restricted-syntax": ["error", ...rules] });

export default defineConfig(
  { ignores: ["dist", ".output", ".vinxi"] },
  {
    extends: [js.configs.recommended, ...tseslint.configs.recommended],
    files: ["**/*.{ts,tsx}"],
    languageOptions: {
      ecmaVersion: 2020,
      globals: globals.browser,
    },
    plugins: {
      "react-hooks": reactHooks,
      "react-refresh": reactRefresh,
    },
    rules: {
      ...reactHooks.configs.recommended.rules,
      "no-restricted-imports": [
        "error",
        {
          paths: [
            {
              name: "server-only",
              message:
                "TanStack Start does not use the Next.js `server-only` package. Rename the module to `*.server.ts` or mark it with `@tanstack/react-start/server-only`.",
            },
          ],
        },
      ],
      "no-console": "error",
      "react-refresh/only-export-components": ["warn", { allowConstantExport: true }],
      "@typescript-eslint/no-unused-vars": [
        "error",
        { argsIgnorePattern: "^_", varsIgnorePattern: "^_", ignoreRestSiblings: true },
      ],
    },
  },
  // later entries replace the rule for their files: the dialog components may draw overlays, the
  // demo answers requests itself, lib/auth owns the token, route heads set the page titles, and
  // CategoryMotif draws decorative Turkish words (the ui and stashed components are not ours)
  {
    files: ["src/**/*.{ts,tsx}"],
    rules: restrict(overlay, bearer, token, ...i18nText, turkishJsx),
  },
  {
    files: ["src/routes/*.{ts,tsx}"],
    rules: restrict(
      overlay,
      bearer,
      token,
      ...i18nText,
      turkishJsx,
      literalTitle,
      literalDescription,
    ),
  },
  { files: ["src/components/ui/**"], rules: restrict(bearer, token, ...i18nText) },
  { files: ["src/components/Modal.tsx"], rules: restrict(bearer, token, ...i18nText, turkishJsx) },
  {
    files: ["src/components/stashed/**", "src/components/landing/CategoryMotif.tsx"],
    rules: restrict(overlay, bearer, token, ...i18nText),
  },
  { files: ["src/demo/**"], rules: restrict(overlay, token, ...i18nText, turkishJsx) },
  { files: ["src/lib/auth.ts", "src/lib/auth.test.ts"], rules: restrict(overlay, ...i18nText) },
  // server-side SSR error handlers and the build/test scripts log to the terminal on purpose
  { files: ["src/server.ts", "src/start.ts", "scripts/**"], rules: { "no-console": "off" } },
  eslintPluginPrettier,
);
