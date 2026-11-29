import { useTranslation } from "react-i18next";
import { authInputClass, authLabelClass } from "@/components/AuthShell";

/**
 * The sign-up address and its e-mail code: send the code, then type it before its clock runs out
 * (or ask again, which resends the still-valid code).
 */
export function EmailCodeField({
  email,
  onEmail,
  code,
  onCode,
  sent,
  sending,
  msLeft,
  ttlMs,
  onSend,
  onChangeEmail,
}: {
  email: string;
  onEmail: (v: string) => void;
  code: string;
  onCode: (v: string) => void;
  sent: boolean;
  sending: boolean;
  /** Time left on the code; 0 once it expired. */
  msLeft: number;
  ttlMs: number;
  onSend: () => void;
  /** Unlocks the address so a typo can be fixed without reloading. */
  onChangeEmail: () => void;
}) {
  const { t } = useTranslation();
  const clock = `${Math.floor(msLeft / 60000)}:${String(Math.floor((msLeft % 60000) / 1000)).padStart(2, "0")}`;
  return (
    <>
      <div>
        <label htmlFor="reg-email" className={authLabelClass}>
          {t("register.email")}
        </label>
        <div className="flex gap-2">
          <input
            id="reg-email"
            type="email"
            required
            autoComplete="email"
            className={`${authInputClass} min-w-0 flex-1 disabled:opacity-60`}
            value={email}
            onChange={(e) => onEmail(e.target.value)}
            disabled={sent}
          />
          <button
            type="button"
            onClick={sent ? onChangeEmail : onSend}
            disabled={sending || (!sent && !email)}
            className="whitespace-nowrap rounded-xl border border-border bg-secondary px-4 text-sm font-medium text-foreground transition-colors hover:border-gold/60 disabled:opacity-50"
          >
            {sending
              ? t("register.sending")
              : sent
                ? t("register.changeEmail")
                : t("register.sendCode")}
          </button>
        </div>
      </div>

      {sent && (
        <div className="animate-in fade-in slide-in-from-top-2 duration-300">
          <label htmlFor="reg-code" className={authLabelClass}>
            {t("register.verificationCode")}
          </label>
          <input
            id="reg-code"
            type="text"
            required
            autoCapitalize="characters"
            autoComplete="one-time-code"
            spellCheck={false}
            maxLength={12}
            placeholder={t("register.codePlaceholder")}
            className={`${authInputClass} uppercase tracking-[0.3em]`}
            value={code}
            onChange={(e) => onCode(e.target.value)}
          />
          {msLeft > 0 ? (
            <div className="mt-2" role="timer" aria-live="off">
              <div className="h-1 overflow-hidden rounded-full bg-muted">
                <div
                  className="h-full rounded-full bg-gold transition-[width] duration-1000 ease-linear"
                  style={{ width: `${(msLeft / ttlMs) * 100}%` }}
                />
              </div>
              <p className="mt-1.5 font-mono text-2xs uppercase tracking-[0.14em] text-muted-foreground tabular-nums">
                {t("register.codeExpiresIn", { time: clock })}
              </p>
            </div>
          ) : (
            <p className="mt-2 flex flex-wrap items-center gap-2 text-xs text-destructive">
              {t("register.codeExpired")}
              <button
                type="button"
                onClick={onSend}
                disabled={sending}
                className="font-medium text-gold underline-offset-4 hover:underline disabled:opacity-50"
              >
                {t("register.resendCode")}
              </button>
            </p>
          )}
        </div>
      )}
    </>
  );
}
