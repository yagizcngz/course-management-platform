import { useState } from "react";
import { Eye, Mail, Sparkles } from "lucide-react";
import { useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { API_BASE, type Profile } from "@/lib/api";
import { authHeaders } from "@/lib/auth";
import { getReduceMotion, setReduceMotion } from "@/lib/motionPref";
import { Panel, SwitchRow } from "./ui";

type Flags = Pick<Profile, "receiveEmailNotifications" | "isProfilePublic">;

/** Saves a profile switch at once (the API takes the whole profile); a failed save puts it back. */
function useSaveFlag(profile: Profile) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  return async (flags: Partial<Flags>) => {
    const next = { ...profile, ...flags };
    queryClient.setQueryData(["/api/profile/me"], next);
    const res = await fetch(`${API_BASE}/api/profile/me`, {
      method: "PUT",
      headers: authHeaders(),
      body: JSON.stringify({
        firstName: next.firstName,
        lastName: next.lastName,
        aboutMe: next.aboutMe,
        profilePictureUrl: next.profilePictureUrl,
        isProfilePublic: next.isProfilePublic,
        receiveEmailNotifications: next.receiveEmailNotifications,
      }),
    }).catch(() => null);
    if (res?.ok) toast.success(t("settings.success"));
    else {
      queryClient.setQueryData(["/api/profile/me"], profile);
      toast.error(t("settings.system.updateFailed"));
    }
  };
}

/** E-mail notifications (saved on the account) and reduced motion (this browser only). */
export function PreferencesTab({ profile }: { profile: Profile }) {
  const { t } = useTranslation();
  const save = useSaveFlag(profile);
  const [reduceMotion, setReduceMotionState] = useState(getReduceMotion);
  return (
    <div className="grid gap-6 md:grid-cols-2">
      <Panel no="01" title={t("settings.preferences.emailNotifications")} icon={<Mail />}>
        <p className="text-sm text-muted-foreground">{t("settings.preferences.description")}</p>
        <SwitchRow
          label={t("settings.preferences.receiveNotifications")}
          checked={profile.receiveEmailNotifications}
          onChange={(v) => save({ receiveEmailNotifications: v })}
        />
      </Panel>
      <Panel no="02" title={t("settings.preferences.motionTitle")} icon={<Sparkles />}>
        <p className="text-sm text-muted-foreground">{t("settings.preferences.motionDesc")}</p>
        <SwitchRow
          label={t("settings.preferences.reduceMotion")}
          checked={reduceMotion}
          onChange={(v) => {
            setReduceMotion(v);
            setReduceMotionState(v);
          }}
        />
      </Panel>
    </div>
  );
}

/** Whether other members can open the profile. */
export function PrivacyTab({ profile }: { profile: Profile }) {
  const { t } = useTranslation();
  const save = useSaveFlag(profile);
  return (
    <Panel no="01" title={t("settings.privacy.visibilityTitle")} icon={<Eye />}>
      <p className="text-sm text-muted-foreground">{t("settings.privacy.visibilityDesc")}</p>
      <SwitchRow
        label={t("settings.privacy.publicProfile")}
        checked={profile.isProfilePublic}
        onChange={(v) => save({ isProfilePublic: v })}
      />
    </Panel>
  );
}
