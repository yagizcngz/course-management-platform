import { useState } from "react";
import { Database, Plus, Trash2 } from "lucide-react";
import { useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { useSystemSettings } from "@/hooks/queries";
import { API_BASE, type SystemSetting } from "@/lib/api";
import { authHeaders } from "@/lib/auth";
import { pillButton } from "@/lib/utils";
import { LoadFailed } from "@/components/LoadFailed";
import { Panel, field } from "./ui";

const KNOWN_SETTINGS = ["TEACHER_SHARE_PERCENT"];

/** Admin key/value settings: edit on blur, add a known key, delete with a confirm. */
export function SystemSettingsPanel() {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();
  const { data: settings = [], isError } = useSystemSettings();
  const [key, setKey] = useState("");
  const [value, setValue] = useState("");
  const [desc, setDesc] = useState("");
  const reload = () => queryClient.invalidateQueries({ queryKey: ["/api/systemsettings"] });

  const put = (k: string, body: object) =>
    fetch(`${API_BASE}/api/systemsettings/${k}`, {
      method: "PUT",
      headers: authHeaders(),
      body: JSON.stringify(body),
    }).catch(() => null);

  const save = async (setting: SystemSetting, next: string) => {
    if (next === setting.settingValue) return;
    const res = await put(setting.settingKey, {
      settingValue: next,
      description: setting.description,
    });
    if (res?.ok) {
      toast.success(t("settings.system.updateSuccess"));
      reload();
    } else toast.error(t("settings.system.updateFailed"));
  };

  const add = async () => {
    if (!key || !value) return;
    const res = await put(key, { settingValue: value, description: desc });
    if (res?.ok) {
      toast.success(t("settings.system.addSuccess"));
      setKey("");
      setValue("");
      setDesc("");
      reload();
    } else toast.error(t("settings.system.addFailed"));
  };

  const remove = async (k: string) => {
    const res = await fetch(`${API_BASE}/api/systemsettings/${k}`, {
      method: "DELETE",
      headers: authHeaders(),
    }).catch(() => null);
    if (res?.ok) {
      toast.success(t("settings.system.deleteSuccess"));
      reload();
    } else toast.error(t("settings.system.deleteFailed"));
  };

  return (
    <Panel no="01" title={t("settings.system.title")} icon={<Database />}>
      <p className="text-sm text-muted-foreground">{t("settings.system.description")}</p>
      {isError && <LoadFailed />}
      <ul className="space-y-3">
        {settings.map((setting) => (
          <li
            key={setting.settingKey}
            className="flex min-w-0 items-start gap-4 rounded-lg border border-border p-4"
          >
            <div className="min-w-0 flex-1 space-y-2">
              <label
                htmlFor={`setting-${setting.settingKey}`}
                className="block font-mono text-xs uppercase tracking-[0.12em] text-gold"
              >
                {setting.settingKey}
              </label>
              <p className="text-sm text-muted-foreground">
                {i18n.exists(`settings.system.keys.${setting.settingKey}`)
                  ? t(`settings.system.keys.${setting.settingKey}`)
                  : setting.description || "-"}
              </p>
              <input
                id={`setting-${setting.settingKey}`}
                className={field}
                defaultValue={setting.settingValue}
                onBlur={(e) => save(setting, e.target.value)}
              />
            </div>
            <ConfirmDialog
              title={t("settings.system.deleteTitle")}
              description={`"${setting.settingKey}" ${t("settings.system.deleteConfirm")}`}
              confirmLabel={t("settings.system.deleteBtn")}
              onConfirm={() => remove(setting.settingKey)}
            >
              <button
                type="button"
                aria-label={`${t("settings.system.deleteBtn")}: ${setting.settingKey}`}
                className="rounded-full p-2 text-destructive transition-colors hover:bg-destructive/10"
              >
                <Trash2 className="size-4" />
              </button>
            </ConfirmDialog>
          </li>
        ))}
      </ul>

      <div className="space-y-4 border-t border-border pt-6">
        <h3 className="font-serif text-xl">{t("settings.system.newSettingTitle")}</h3>
        <div className="grid gap-3 md:grid-cols-3">
          <select
            aria-label={t("settings.system.keyPlaceholder")}
            className={field}
            value={key}
            onChange={(e) => setKey(e.target.value)}
          >
            <option value="" disabled>
              {t("settings.system.keyPlaceholder")}
            </option>
            {KNOWN_SETTINGS.map((k) => (
              <option key={k} value={k}>
                {k}
              </option>
            ))}
          </select>
          <input
            aria-label={t("settings.system.valuePlaceholder")}
            placeholder={t("settings.system.valuePlaceholder")}
            className={field}
            value={value}
            onChange={(e) => setValue(e.target.value)}
          />
          <input
            aria-label={t("settings.system.descPlaceholder")}
            placeholder={t("settings.system.descPlaceholder")}
            className={field}
            value={desc}
            onChange={(e) => setDesc(e.target.value)}
          />
        </div>
        {key && <p className="text-xs text-muted-foreground">{t(`settings.system.keys.${key}`)}</p>}
        <button type="button" onClick={add} className={pillButton.primary}>
          <Plus className="size-4" /> {t("settings.system.addBtn")}
        </button>
      </div>
    </Panel>
  );
}
