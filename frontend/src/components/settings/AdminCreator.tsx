import { useState, type ChangeEvent, type FormEvent } from "react";
import { ShieldPlus } from "lucide-react";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { API_BASE } from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";
import { pillButton } from "@/lib/utils";
import { Panel, field } from "./ui";

const empty = { firstName: "", lastName: "", username: "", email: "", password: "" };

/** Opens another administrator account; the server checks the caller's admin role from the token. */
export function AdminCreator() {
  const { t } = useTranslation();
  const [form, setForm] = useState(empty);
  const [busy, setBusy] = useState(false);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    setBusy(true);
    try {
      const res = await fetch(`${API_BASE}/api/auth/admin-create`, {
        method: "POST",
        headers: authHeaders(),
        body: JSON.stringify({ ...form, role: "Admin" }),
      });
      if (!res.ok) throw new Error(await readError(res, t("settings.admins.failed")));
      toast.success(t("settings.admins.created", { username: form.username }));
      setForm(empty);
    } catch (err) {
      toast.error((err as Error).message);
    } finally {
      setBusy(false);
    }
  };

  // each input is named by its placeholder text, which stays visible until typed over
  const input = (
    k: keyof typeof empty,
    label: string,
    extra: { type?: string; autoComplete?: string; minLength?: number; className?: string } = {},
  ) => (
    <input
      required
      aria-label={label}
      placeholder={label}
      value={form[k]}
      onChange={(e: ChangeEvent<HTMLInputElement>) =>
        setForm((f) => ({ ...f, [k]: e.target.value }))
      }
      {...extra}
      className={`${field} ${extra.className ?? ""}`}
    />
  );

  return (
    <Panel no="02" title={t("settings.admins.title")} icon={<ShieldPlus />}>
      <p className="text-sm text-muted-foreground">{t("settings.admins.description")}</p>
      <form onSubmit={submit} className="grid gap-3 md:grid-cols-2">
        {input("firstName", t("register.firstName"))}
        {input("lastName", t("register.lastName"))}
        {input("username", t("register.username"), { autoComplete: "off" })}
        {input("email", t("register.email"), { type: "email", autoComplete: "off" })}
        {input("password", t("register.password"), {
          type: "password",
          minLength: 8,
          autoComplete: "new-password",
          className: "md:col-span-2",
        })}
        <button type="submit" disabled={busy} className={`${pillButton.primary} w-fit`}>
          <ShieldPlus className="size-4" /> {t("settings.admins.submit")}
        </button>
      </form>
    </Panel>
  );
}
