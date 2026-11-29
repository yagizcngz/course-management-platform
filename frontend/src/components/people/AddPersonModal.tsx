import { useState } from "react";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { X } from "lucide-react";
import { Modal, ModalTitle } from "@/components/Modal";
import { API_BASE, categoryIds } from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";
import { EMAIL_PATTERN } from "@/lib/utils";
import { BranchPicker, TextField } from "./fields";
import { nsOf, type Branches, type PersonKind } from "./types";

/** Creates the login account and the profile together through POST /api/auth/admin-create. */
export function AddPersonModal({
  kind,
  branches,
  onClose,
  onCreated,
}: {
  kind: PersonKind;
  branches?: Branches;
  onClose: () => void;
  onCreated: () => void;
}) {
  const { t } = useTranslation();
  const ns = nsOf(kind);
  const [firstName, setFirstName] = useState("");
  const [lastName, setLastName] = useState("");
  const [email, setEmail] = useState("");
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [branch, setBranch] = useState<string[]>([]);
  const [submitting, setSubmitting] = useState(false);

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!firstName.trim() || !lastName.trim()) {
      toast.error(t(`${ns}.errors.nameRequired`));
      return;
    }

    setSubmitting(true);
    try {
      const res = await fetch(`${API_BASE}/api/auth/admin-create`, {
        method: "POST",
        headers: authHeaders(),
        body: JSON.stringify({
          firstName: firstName.trim(),
          lastName: lastName.trim(),
          username: username.trim(),
          email: email.trim(),
          password,
          role: kind === "student" ? "User" : "Teacher",
          ...(kind === "teacher" && { categoryIds: categoryIds(branches?.list ?? [], branch) }),
        }),
      });
      if (res.ok) {
        toast.success(t(`${ns}.errors.registerSuccess`));
        onCreated();
      } else {
        toast.error(await readError(res, t(`${ns}.errors.registerFailed`)));
      }
    } catch {
      toast.error(t(`${ns}.errors.serverError`));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <Modal onClose={onClose} className="p-6">
      <button
        type="button"
        onClick={onClose}
        aria-label={t("common.close")}
        className="absolute top-4 right-4 text-muted-foreground hover:text-foreground transition-colors"
      >
        <X className="size-5" />
      </button>

      <ModalTitle className="text-xl font-bold mb-6 tracking-tight">
        {t(kind === "student" ? "students.addStudentTitle" : "teachers.addTeacherTitle")}
      </ModalTitle>

      <form onSubmit={submit} className="space-y-4">
        <div className="grid grid-cols-2 gap-3">
          <TextField
            label={t(`${ns}.firstName`)}
            required
            value={firstName}
            onChange={setFirstName}
          />
          <TextField label={t(`${ns}.lastName`)} required value={lastName} onChange={setLastName} />
        </div>
        <TextField
          label={t(`${ns}.email`)}
          type="email"
          required
          pattern={EMAIL_PATTERN}
          title={t(`${ns}.emailTitle`)}
          value={email}
          onChange={setEmail}
        />
        <TextField
          label={t(`${ns}.usernameLabel`)}
          required
          value={username}
          onChange={setUsername}
        />
        <TextField
          label={t(`${ns}.password`)}
          type="password"
          required
          value={password}
          onChange={setPassword}
        />

        {branches && (
          <BranchPicker
            names={branches.names}
            selected={branch}
            onChange={setBranch}
            legend={t("teachers.branch")}
            warning={t("teachers.branchWarning")}
            className="grid-cols-2"
          />
        )}

        <div className="pt-4 flex gap-3">
          <button
            type="button"
            onClick={onClose}
            disabled={submitting}
            className="flex-1 py-2.5 px-4 bg-muted text-muted-foreground text-sm font-medium hover:bg-muted/80 rounded-md transition-colors disabled:opacity-50"
          >
            {t(`${ns}.cancel`)}
          </button>
          <button
            type="submit"
            disabled={submitting}
            className="flex-1 py-2.5 px-4 bg-foreground text-background text-sm font-medium hover:opacity-90 rounded-md transition-opacity disabled:opacity-50"
          >
            {submitting ? t(`${ns}.saving`) : t(`${ns}.save`)}
          </button>
        </div>
      </form>
    </Modal>
  );
}
