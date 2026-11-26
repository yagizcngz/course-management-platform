// Settings sections; admins have no wallet (purchases), only admins see system and categories.
export const SETTINGS_TABS = [
  "account",
  "security",
  "preferences",
  "privacy",
  "purchases",
  "system",
  "categories",
] as const;
export type SettingsTab = (typeof SETTINGS_TABS)[number];

const ADMIN_ONLY: SettingsTab[] = ["system", "categories"];

export const tabsFor = (isAdmin: boolean) =>
  SETTINGS_TABS.filter((tab) =>
    tab === "purchases" ? !isAdmin : !ADMIN_ONLY.includes(tab) || isAdmin,
  );

/** Tab an arrow, Home or End key moves to from `current` (wrapping), or undefined for any other key. */
export const tabForKey = (tabs: readonly SettingsTab[], current: SettingsTab, key: string) => {
  const i = tabs.indexOf(current);
  const next = { ArrowRight: i + 1, ArrowLeft: i - 1 + tabs.length, Home: 0, End: tabs.length - 1 }[
    key
  ];
  return next === undefined ? undefined : tabs[next % tabs.length];
};

/** ?tab= the role does not have (a student's ?tab=system) opens the account section instead of an empty page. */
export const tabOrDefault = (tab: SettingsTab | undefined, isAdmin: boolean): SettingsTab =>
  tab && tabsFor(isAdmin).includes(tab) ? tab : "account";
