import { useState, type FormEvent } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { Link } from "@tanstack/react-router";
import { ArrowRight, User as UserIcon } from "lucide-react";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { API_BASE, type Profile } from "@/lib/api";
import { authHeaders, clearSession, readError } from "@/lib/auth";
import { pillButton } from "@/lib/utils";
import { Panel, field } from "./ui";

/** Username and e-mail (changed with a code sent to the new address), plus a link to the profile. */
export function AccountTab({ profile }: { profile: Profile }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const [username, setUsername] = useState(profile.username);
  const [email, setEmail] = useState(profile.email);
  // e-mail change: the current password sends a code to the new address, the code confirms it
  const [emailPassword, setEmailPassword] = useState("");
  const [emailCode, setEmailCode] = useState("");
  const [codeSent, setCodeSent] = useState(false);
  const [saving, setSaving] = useState(false);

  const send = async (path: string, method: string, body: object, fallback: string) => {
    setSaving(true);
    try {
      const res = await fetch(`${API_BASE}${path}`, {
        method,
        headers: authHeaders(),
        body: JSON.stringify(body),
      });
      if (res.ok) return true;
      toast.error(await readError(res, fallback));
    } catch {
      toast.error(t("courses.errors.serverError"));
    } finally {
      setSaving(false);
    }
    return false;
  };

  const changeUsername = async (e: FormEvent) => {
    e.preventDefault();
    const ok = await send(
      "/api/profile/change-username",
      "PUT",
      { newUsername: username },
      t("settings.errors.usernameFailed"),
    );
    if (!ok) return;
    // the token carries the old name, so sign in again
    toast.success(t("settings.success"));
    setTimeout(() => {
      clearSession();
      window.location.href = "/login";
    }, 1500);
  };

  const changeEmail = async (e: FormEvent) => {
    e.preventDefault();
    const fallback = t("settings.errors.emailFailed");
    if (codeSent) {
      if (
        !(await send(
          "/api/profile/change-email",
          "PUT",
          { newEmail: email, verificationCode: emailCode },
          fallback,
        ))
      )
        return;
      toast.success(t("settings.success"));
      setCodeSent(false);
      setEmailCode("");
      queryClient.invalidateQueries({ queryKey: ["/api/profile/me"] }); // other pages read the address from it
    } else {
      if (
        !(await send(
          "/api/profile/change-email/send-code",
          "POST",
          { newEmail: email, currentPassword: emailPassword },
          fallback,
        ))
      )
        return;
      toast.success(t("settings.account.emailCodeSent"));
      setCodeSent(true);
      setEmailPassword("");
    }
  };

  return (
    <div className="grid gap-6 md:grid-cols-2">
      <Panel no="01" title={t("settings.account.identityTitle")} icon={<UserIcon />}>
        <p className="text-sm text-muted-foreground">{t("settings.account.description")}</p>
        <form onSubmit={changeUsername} className="space-y-1.5">
          <label htmlFor="set-username" className="text-sm font-medium">
            {t("settings.account.username")}
          </label>
          <div className="flex gap-2">
            <input
              id="set-username"
              className={field}
              value={username}
              onChange={(e) => setUsername(e.target.value)}
            />
            <button type="submit" disabled={saving} className={pillButton.outline}>
              {t("settings.account.updateUsername")}
            </button>
          </div>
          <p className="text-xs text-muted-foreground">{t("settings.account.usernameHint")}</p>
        </form>
        <form onSubmit={changeEmail} className="space-y-1.5">
          <label htmlFor="set-email" className="text-sm font-medium">
            {t("settings.account.email")}
          </label>
          <input
            id="set-email"
            type="email"
            required
            className={field}
            value={email}
            onChange={(e) => {
              setEmail(e.target.value);
              setCodeSent(false);
            }}
          />
          <div className="flex gap-2">
            {codeSent ? (
              <input
                aria-label={t("register.verificationCode")}
                placeholder={t("register.verificationCode")}
                inputMode="numeric"
                autoComplete="one-time-code"
                required
                className={field}
                value={emailCode}
                onChange={(e) => setEmailCode(e.target.value.trim())}
              />
            ) : (
              <input
                type="password"
                aria-label={t("settings.account.currentPassword")}
                placeholder={t("settings.account.currentPassword")}
                autoComplete="current-password"
                required
                className={field}
                value={emailPassword}
                onChange={(e) => setEmailPassword(e.target.value)}
              />
            )}
            <button type="submit" disabled={saving} className={pillButton.outline}>
              {codeSent ? t("settings.account.updateEmail") : t("register.sendCode")}
            </button>
          </div>
          {codeSent && (
            <p className="text-xs text-muted-foreground">{t("settings.account.emailCodeSent")}</p>
          )}
        </form>
      </Panel>

      <Panel no="02" title={t("settings.account.profileTitle")} icon={<UserIcon />}>
        <p className="text-sm text-muted-foreground">{t("settings.account.profileDesc")}</p>
        <Link to="/profil" className={pillButton.outline}>
          {t("settings.account.openProfile")}
          <ArrowRight className="size-4" />
        </Link>
      </Panel>
    </div>
  );
}
