import { useState, type FormEvent } from "react";
import { Lock, Trash2 } from "lucide-react";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { API_BASE } from "@/lib/api";
import { authHeaders, clearSession, readError } from "@/lib/auth";
import { pillButton } from "@/lib/utils";
import { Panel, field } from "./ui";

/** Password change, and closing the account (asks for the password, so a stolen token alone cannot). */
export function SecurityTab() {
  const { t } = useTranslation();
  const [currentPassword, setCurrentPassword] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [deletePassword, setDeletePassword] = useState("");
  const [saving, setSaving] = useState(false);

  const changePassword = async (e: FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      const res = await fetch(`${API_BASE}/api/profile/change-password`, {
        method: "PUT",
        headers: authHeaders(),
        body: JSON.stringify({ currentPassword, newPassword }),
      });
      if (!res.ok) {
        toast.error(await readError(res, t("settings.errors.passwordFailed")));
        return;
      }
      // the server ends every session on a password change, this one included
      toast.success(t("settings.account.passwordChangedRelogin"));
      setCurrentPassword("");
      setNewPassword("");
      setTimeout(() => {
        clearSession();
        window.location.href = "/login";
      }, 1500);
    } catch {
      toast.error(t("courses.errors.serverError"));
    } finally {
      setSaving(false);
    }
  };

  const deleteAccount = async () => {
    try {
      const res = await fetch(`${API_BASE}/api/profile/me`, {
        method: "DELETE",
        headers: authHeaders(),
        body: JSON.stringify({ currentPassword: deletePassword }),
      });
      setDeletePassword("");
      if (!res.ok) throw new Error(await readError(res, t("settings.profile.deleteError")));
      clearSession();
      window.location.href = "/";
    } catch (e) {
      toast.error((e as Error).message);
    }
  };

  return (
    <div className="grid gap-6 md:grid-cols-2">
      <Panel no="01" title={t("settings.account.changePassword")} icon={<Lock />}>
        <form onSubmit={changePassword} className="space-y-4">
          <div className="space-y-1.5">
            <label htmlFor="set-current" className="text-sm font-medium">
              {t("settings.account.currentPassword")}
            </label>
            <input
              id="set-current"
              type="password"
              required
              autoComplete="current-password"
              className={field}
              value={currentPassword}
              onChange={(e) => setCurrentPassword(e.target.value)}
            />
          </div>
          <div className="space-y-1.5">
            <label htmlFor="set-new" className="text-sm font-medium">
              {t("settings.account.newPassword")}
            </label>
            <input
              id="set-new"
              type="password"
              required
              minLength={8}
              autoComplete="new-password"
              className={field}
              value={newPassword}
              onChange={(e) => setNewPassword(e.target.value)}
            />
            <p className="text-xs text-muted-foreground">
              {t("backendErrors.passwordTooShort", { count: 8 })}
            </p>
          </div>
          <button type="submit" disabled={saving} className={pillButton.primary}>
            {t("settings.account.changePassword")}
          </button>
        </form>
      </Panel>

      <section className="flex min-w-0 flex-col gap-5 rounded-xl border border-destructive/40 bg-card p-6">
        <div>
          <p className="font-mono text-2xs uppercase tracking-[0.16em] text-destructive">02</p>
          <h2 className="mt-1 font-serif text-2xl leading-tight">
            {t("settings.profile.manageAccount")}
          </h2>
        </div>
        <div className="flex flex-1 flex-col items-start justify-between gap-4">
          <p className="text-sm text-muted-foreground">{t("settings.profile.manageAccountDesc")}</p>
          <ConfirmDialog
            title={t("settings.profile.deleteAccount")}
            description={
              <>
                {t("settings.profile.deleteConfirm")}
                <input
                  type="password"
                  aria-label={t("settings.account.currentPassword")}
                  placeholder={t("settings.account.currentPassword")}
                  autoComplete="current-password"
                  className={`${field} mt-3`}
                  value={deletePassword}
                  onChange={(e) => setDeletePassword(e.target.value)}
                />
              </>
            }
            confirmLabel={t("settings.profile.deleteAccount")}
            onConfirm={deleteAccount}
          >
            <button type="button" className={pillButton.danger}>
              <Trash2 className="size-4" />
              {t("settings.profile.deleteAccount")}
            </button>
          </ConfirmDialog>
        </div>
      </section>
    </div>
  );
}
