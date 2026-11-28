import i18n from "i18next";

/** Locale groups for text that comes from the data (category names, course titles, ...), under `dynamic.*`. */
export type DynamicKind =
  "categories" | "subCategories" | "topics" | "courses" | "descriptions" | "categoryDescriptions";

/**
 * The current language's wording of a stored value (a category name, a course title, ...) when the
 * locale files have one, else `fallback` (the stored value itself unless given).
 */
export const dynamicLabel = (kind: DynamicKind, value: string, fallback: string = value) =>
  i18n.exists(`dynamic.${kind}.${value}`) ? i18n.t(`dynamic.${kind}.${value}`) : fallback;
