import { createFileRoute, useNavigate } from "@tanstack/react-router";
import { useTranslation } from "react-i18next";
import { PageHeader } from "@/components/PageHeader";
import { AccountTab } from "@/components/settings/AccountTab";
import { AdminCreator } from "@/components/settings/AdminCreator";
import { CategoriesPanel } from "@/components/settings/CategoriesPanel";
import { PreferencesTab, PrivacyTab } from "@/components/settings/FlagTabs";
import { PurchasesTab } from "@/components/settings/PurchasesTab";
import { SecurityTab } from "@/components/settings/SecurityTab";
import { SystemSettingsPanel } from "@/components/settings/SystemSettingsPanel";
import { LoadFailed } from "@/components/settings/ui";
import { useProfile } from "@/hooks/queries";
import { getRoleFromToken, isAdminRole } from "@/lib/auth";
import { chip } from "@/lib/utils";
import {
  SETTINGS_TABS,
  tabForKey,
  tabOrDefault,
  tabsFor,
  type SettingsTab as Tab,
} from "@/lib/settingsTabs";

export const Route = createFileRoute("/_authenticated/ayarlar")({
  component: SettingsPage,
  // ?tab= opens a section directly (links from the help centre and the wallet)
  validateSearch: (search: Record<string, unknown>): { tab?: Tab } =>
    SETTINGS_TABS.includes(search.tab as Tab) ? { tab: search.tab as Tab } : {},
});

function SettingsPage() {
  const { t } = useTranslation();
  const navigate = useNavigate({ from: "/ayarlar" });
  const isAdmin = isAdminRole(getRoleFromToken());
  const activeTab = tabOrDefault(Route.useSearch().tab, isAdmin);
  const setActiveTab = (tab: Tab) =>
    navigate({ search: tab === "account" ? {} : { tab }, replace: true, resetScroll: false });
  const { data: profile, isPending, isError } = useProfile();
  const tabs = tabsFor(isAdmin).map((id) => ({ id, label: t(`settings.tabs.${id}`) }));

  if (isPending)
    return (
      <>
        <PageHeader crumb={t("sidebar.settings")} />
        <div className="p-8 flex justify-center" aria-busy="true">
          <div className="size-8 border-4 border-primary border-t-transparent rounded-full animate-spin" />
        </div>
      </>
    );

  // the account forms start from the profile, so without it they would send blanks
  const needsProfile = (body: (p: NonNullable<typeof profile>) => React.ReactNode) =>
    isError || !profile ? <LoadFailed /> : body(profile);

  return (
    <>
      <PageHeader crumb={t("sidebar.settings")} />
      <div className="mx-auto w-full max-w-5xl space-y-8 p-4 md:p-8 animate-reveal">
        <div className="space-y-3">
          <p className="font-mono text-2xs uppercase tracking-[0.18em] text-gold">
            {t("settings.eyebrow")}
          </p>
          <h1 className="font-serif text-5xl leading-none">{t("settings.title")}</h1>
          <p className="max-w-2xl text-muted-foreground">{t("settings.intro")}</p>
        </div>

        <div role="tablist" aria-label={t("settings.title")} className="flex flex-wrap gap-2">
          {tabs.map((tab, i) => (
            <button
              key={tab.id}
              type="button"
              id={`settings-tab-${tab.id}`}
              role="tab"
              aria-selected={activeTab === tab.id}
              aria-controls={activeTab === tab.id ? "settings-panel" : undefined}
              // roving focus: Tab enters the active tab, arrows move between tabs
              tabIndex={activeTab === tab.id ? 0 : -1}
              onClick={() => setActiveTab(tab.id)}
              onKeyDown={(e) => {
                const next = tabForKey(
                  tabs.map((x) => x.id),
                  tab.id,
                  e.key,
                );
                if (!next) return;
                e.preventDefault();
                setActiveTab(next);
                document.getElementById(`settings-tab-${next}`)?.focus();
              }}
              className={chip(activeTab === tab.id)}
            >
              <span className="font-mono text-2xs opacity-70">
                {String(i + 1).padStart(2, "0")}
              </span>
              {tab.label}
            </button>
          ))}
        </div>

        <div
          role="tabpanel"
          id="settings-panel"
          aria-labelledby={`settings-tab-${activeTab}`}
          tabIndex={0}
          className="space-y-8"
        >
          {activeTab === "account" && needsProfile((p) => <AccountTab profile={p} />)}
          {activeTab === "security" && <SecurityTab />}
          {activeTab === "preferences" && needsProfile((p) => <PreferencesTab profile={p} />)}
          {activeTab === "privacy" && needsProfile((p) => <PrivacyTab profile={p} />)}
          {activeTab === "purchases" && !isAdmin && <PurchasesTab />}
          {activeTab === "system" && isAdmin && (
            <>
              <SystemSettingsPanel />
              <AdminCreator />
            </>
          )}
          {activeTab === "categories" && isAdmin && <CategoriesPanel />}
        </div>
      </div>
    </>
  );
}
