import { keepsSignupCode } from "@/lib/loginError";
import { useEffect, useState } from "react";
import { createFileRoute, useNavigate, Link } from "@tanstack/react-router";
import { useTranslation } from "react-i18next";

import { API_BASE, categoryIds } from "@/lib/api";
import { useCategories } from "@/hooks/queries";

import { readError } from "@/lib/auth";
import { AuthShell, authButtonClass, authInputClass, authLabelClass } from "@/components/AuthShell";
import { CelestialScene } from "@/components/effects/three/CelestialScene";
import { AlertCircle, ArrowRight, Loader2 } from "lucide-react";
import { EmailCodeField } from "@/components/register/EmailCodeField";
import { RolePicker, TeacherFields } from "@/components/register/RoleFields";
import { useLater } from "@/hooks/useLater";
import { SplitHeadline } from "@/components/motion";
import { toast } from "sonner";

const MIN_BIO = 40; // AuthController.MinTeacherBio
const MIN_PASSWORD = 8; // AuthController.MinPasswordLength
const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const CODE_TTL_MS = 5 * 60 * 1000; // AuthController keeps the e-mail code for five minutes
const CODE_LENGTH = 8; // VerificationCodeService.LetterCodeLength
export const Route = createFileRoute("/register")({
  component: RegisterPage,
});

function RegisterPage() {
  const { t } = useTranslation();
  const navigate = useNavigate({ from: "/register" });
  const later = useLater();
  const { list: categoryList, names: categories, isError: categoriesFailed } = useCategories();

  const [firstName, setFirstName] = useState("");
  const [lastName, setLastName] = useState("");
  const [username, setUsername] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [asTeacher, setAsTeacher] = useState(false);
  const [branch, setBranch] = useState("");
  const [aboutMe, setAboutMe] = useState("");
  const [verificationCode, setVerificationCode] = useState("");
  const [isEmailSent, setIsEmailSent] = useState(false);
  const [isSending, setIsSending] = useState(false);
  const [error, setError] = useState("");
  const [successMsg, setSuccessMsg] = useState("");
  // drive the panel: the sun flares on success and the sky flickers on every failed attempt
  const [registered, setRegistered] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [failures, setFailures] = useState(0);
  const [codeExpiresAt, setCodeExpiresAt] = useState<number | null>(null);
  const [now, setNow] = useState(() => Date.now());

  // ticks once a second only while a code is waiting to be used
  useEffect(() => {
    if (!isEmailSent) return;
    const id = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(id);
  }, [isEmailSent]);
  const codeLeft = codeExpiresAt ? Math.max(0, codeExpiresAt - now) : 0;

  const handleRegister = async (e: React.FormEvent) => {
    e.preventDefault();
    if (submitting || registered) return;
    setError("");
    setSubmitting(true);

    try {
      if (!EMAIL_RE.test(email.trim())) {
        setError(t("register.invalidEmail"));
        return;
      }
      // checked here too so a missing field never costs a round trip
      if (password.length < MIN_PASSWORD) {
        setError(t("register.passwordTooShort", { count: MIN_PASSWORD }));
        return;
      }
      if (asTeacher && !branch) {
        setError(t("register.branchRequired"));
        return;
      }
      if (asTeacher && aboutMe.trim().length < MIN_BIO) {
        setError(t("register.bioTooShort", { count: MIN_BIO }));
        return;
      }
      const response = await fetch(`${API_BASE}/api/auth/register`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          firstName,
          lastName,
          username,
          email,
          password,
          verificationCode: verificationCode.trim(),
          applyAsTeacher: asTeacher,
          categoryIds: asTeacher ? categoryIds(categoryList, [branch]) : null,
          aboutMe: asTeacher ? aboutMe.trim() : null,
        }),
      });

      if (response.ok) {
        const data = await response.json().catch(() => null);
        if (data?.teacherApplication === "Pending") toast.success(t("register.applicationSent"));
        setRegistered(true);
        later(() => navigate({ to: "/login" }), 900);
      } else {
        // the email code stays valid after a failed attempt, so the user only fixes the field
        const apiText = await response
          .clone()
          .text()
          .catch(() => "");
        const raw = await readError(response, t("register.registerError"));
        const keepsCode = keepsSignupCode(response.status, apiText);
        setError(raw + (keepsCode ? ` ${t("register.codeStillValid")}` : ""));
        setFailures((n) => n + 1);
      }
    } catch {
      setError(t("register.serverError"));
      setFailures((n) => n + 1);
    } finally {
      setSubmitting(false);
    }
  };

  const handleSendVerificationEmail = async () => {
    setError("");
    setSuccessMsg("");
    if (!EMAIL_RE.test(email.trim())) {
      setError(t("register.invalidEmail"));
      return;
    }

    setIsSending(true);
    try {
      const response = await fetch(`${API_BASE}/api/auth/send-verification-email`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ email }),
      });

      if (response.ok) {
        // a code that is still valid is sent again, so its clock keeps running from the first send
        const { expiresInSeconds } = await response.json().catch(() => ({}));
        setIsEmailSent(true);
        setCodeExpiresAt(
          Date.now() +
            (typeof expiresInSeconds === "number" ? expiresInSeconds * 1000 : CODE_TTL_MS),
        );
        setNow(Date.now());
        setVerificationCode("");
        setSuccessMsg(t("register.emailSentSuccess"));
      } else {
        setError(await readError(response, t("register.codeSendError")));
      }
    } catch {
      setError(t("register.serverError"));
    } finally {
      setIsSending(false);
    }
  };

  // entering the address and confirming its code are separate steps, so filling every visible
  // field leaves exactly one tick open and the panel names it
  const steps: [boolean, string][] = [
    [!!firstName.trim(), t("register.firstName")],
    [!!lastName.trim(), t("register.lastName")],
    [EMAIL_RE.test(email.trim()), t("register.email")],
    [isEmailSent && verificationCode.trim().length === CODE_LENGTH, t("register.stepVerify")],
    [!!username.trim(), t("register.username")],
    [password.length >= MIN_PASSWORD, t("register.password")],
    ...(asTeacher
      ? ([
          [!!branch, t("register.branch")],
          [aboutMe.trim().length >= MIN_BIO, t("register.bio")],
        ] as [boolean, string][])
      : []),
  ];
  const done = steps.filter(([ok]) => ok).length;
  const next = steps.find(([ok]) => !ok)?.[1];

  return (
    <AuthShell
      caption={t("register.panelTitle")}
      eyebrow={t(asTeacher ? "register.panelEyebrowTeacher" : "register.panelEyebrow")}
      steps={{ done, total: steps.length, next }}
      panel={
        <CelestialScene
          done={done}
          total={steps.length}
          mode={asTeacher ? "teacher" : "student"}
          lit={registered}
          shake={failures}
        />
      }
    >
      <p className="mb-4 inline-flex items-center gap-2 font-mono text-2xs uppercase tracking-[0.18em] text-gold">
        <span aria-hidden="true" className="h-px w-6 bg-gold" />
        {t(asTeacher ? "register.panelEyebrowTeacher" : "register.panelEyebrow")}
      </p>
      <h1 className="font-serif text-5xl leading-none">
        <SplitHeadline text={t("register.heading")} />
      </h1>

      {error && (
        <div
          role="alert"
          className="mt-6 flex items-start gap-2.5 rounded-xl border border-destructive/30 bg-destructive/10 p-3 text-sm font-medium text-destructive"
        >
          <AlertCircle aria-hidden="true" className="mt-0.5 size-4 shrink-0" />
          {error}
        </div>
      )}

      <form onSubmit={handleRegister} className="mt-8 space-y-4">
        <div className="grid grid-cols-2 items-end gap-3">
          <div>
            <label htmlFor="reg-first" className={authLabelClass}>
              {t("register.firstName")}
            </label>
            <input
              id="reg-first"
              type="text"
              required
              autoComplete="given-name"
              className={authInputClass}
              value={firstName}
              onChange={(e) => setFirstName(e.target.value)}
            />
          </div>
          <div>
            <label htmlFor="reg-last" className={authLabelClass}>
              {t("register.lastName")}
            </label>
            <input
              id="reg-last"
              type="text"
              required
              autoComplete="family-name"
              className={authInputClass}
              value={lastName}
              onChange={(e) => setLastName(e.target.value)}
            />
          </div>
        </div>

        <EmailCodeField
          email={email}
          onEmail={setEmail}
          code={verificationCode}
          onCode={setVerificationCode}
          sent={isEmailSent}
          sending={isSending}
          msLeft={codeLeft}
          ttlMs={CODE_TTL_MS}
          onSend={handleSendVerificationEmail}
          onChangeEmail={() => {
            setIsEmailSent(false);
            setVerificationCode("");
          }}
        />

        {successMsg && (
          <div
            role="status"
            className="rounded-xl border border-success/30 bg-success/10 p-3 text-center text-sm text-success animate-in fade-in duration-300"
          >
            {successMsg}
          </div>
        )}

        <div>
          <label htmlFor="reg-username" className={authLabelClass}>
            {t("register.username")}
          </label>
          <input
            id="reg-username"
            type="text"
            required
            autoComplete="username"
            className={authInputClass}
            value={username}
            onChange={(e) => setUsername(e.target.value)}
          />
        </div>

        <div>
          <label htmlFor="reg-password" className={authLabelClass}>
            {t("register.password")}
          </label>
          <input
            id="reg-password"
            type="password"
            required
            minLength={MIN_PASSWORD}
            autoComplete="new-password"
            className={authInputClass}
            value={password}
            onChange={(e) => setPassword(e.target.value)}
          />
        </div>

        <RolePicker asTeacher={asTeacher} onChange={setAsTeacher} />

        {asTeacher && (
          <TeacherFields
            categories={categories}
            categoriesFailed={categoriesFailed}
            branch={branch}
            onBranch={setBranch}
            bio={aboutMe}
            onBio={setAboutMe}
            minBio={MIN_BIO}
          />
        )}

        <button
          type="submit"
          disabled={!isEmailSent || codeLeft === 0 || submitting || registered}
          aria-busy={submitting}
          className={`${authButtonClass} group mt-2 inline-flex items-center justify-center gap-2`}
        >
          {submitting ? (
            <>
              <Loader2 aria-hidden="true" className="size-4 animate-spin" />
              {t("register.creating")}
            </>
          ) : (
            <>
              {t("register.createAccountButton")}
              <ArrowRight
                aria-hidden="true"
                className="size-4 transition-transform group-hover:translate-x-0.5"
              />
            </>
          )}
        </button>
      </form>

      <p className="mt-8 text-center text-sm text-muted-foreground">
        {t("register.alreadyHaveAccount")}{" "}
        <Link to="/login" className="font-medium text-gold hover:underline">
          {t("register.login")}
        </Link>
      </p>
    </AuthShell>
  );
}
