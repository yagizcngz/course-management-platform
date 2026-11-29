import { useState } from "react";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { ModalTitle } from "@/components/Modal";
import { API_BASE, categoryIds } from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";
import { BranchPicker, TextField } from "./fields";
import { PhotoField } from "./PhotoField";
import { isTeacher, nsOf, type Branches, type Person, type PersonKind } from "./types";

/** Edit form of the profile modal; saves with PUT and hands the updated record back. */
export function PersonEditForm({
  kind,
  person,
  branches,
  onCancel,
  onSaved,
}: {
  kind: PersonKind;
  person: Person;
  branches?: Branches;
  onCancel: () => void;
  onSaved: (updated: Person) => void;
}) {
  const { t } = useTranslation();
  const ns = nsOf(kind);
  const [firstName, setFirstName] = useState(person.firstName || "");
  const [lastName, setLastName] = useState(person.lastName || "");
  const [email, setEmail] = useState(person.email || "");
  const [aboutMe, setAboutMe] = useState(person.aboutMe || "");
  const [photo, setPhoto] = useState(person.profilePictureUrl || "");
  const [branch, setBranch] = useState<string[]>(() =>
    isTeacher(person)
      ? (person.branch || "")
          .split(",")
          .map((b) => b.trim())
          .filter(Boolean)
      : [],
  );
  const [uploading, setUploading] = useState(false);
  const [saving, setSaving] = useState(false);

  const save = async () => {
    if (!person.id) {
      toast.error(t(`${ns}.errors.idNotFound`));
      return;
    }
    if (!firstName.trim() || !lastName.trim()) {
      toast.error(t(`${ns}.errors.nameRequired`));
      return;
    }
    if (kind === "teacher" && branch.length === 0) {
      toast.error(t("teachers.errors.branchRequired"));
      return;
    }

    const ids = categoryIds(branches?.list ?? [], branch);
    setSaving(true);
    try {
      const res = await fetch(`${API_BASE}/api/${ns}/${person.id}`, {
        method: "PUT",
        headers: authHeaders(),
        body: JSON.stringify({
          firstName,
          lastName,
          email,
          ...(kind === "teacher" && { categoryIds: ids }),
          aboutMe,
          profilePictureUrl: photo,
        }),
      });
      if (res.ok) {
        onSaved({
          ...person,
          firstName,
          lastName,
          email,
          aboutMe,
          profilePictureUrl: photo,
          ...(kind === "teacher" && { branch: branch.join(", "), categoryIds: ids }),
        });
        toast.success(t(`${ns}.errors.updateSuccess`));
      } else {
        toast.error(await readError(res, t(`${ns}.errors.updateFailed`)));
      }
    } catch {
      toast.error(t(`${ns}.errors.serverError`));
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="w-full space-y-4">
      <ModalTitle className="text-lg font-bold text-center mb-2">
        {t(kind === "student" ? "students.editStudent" : "teachers.editTeacher")}
      </ModalTitle>

      <PhotoField
        kind={kind}
        url={photo}
        onUrl={setPhoto}
        name={`${firstName} ${lastName}`}
        uploading={uploading}
        onUploading={setUploading}
      />

      <div className="grid grid-cols-2 gap-3">
        <TextField label={t(`${ns}.firstName`)} value={firstName} onChange={setFirstName} />
        <TextField label={t(`${ns}.lastName`)} value={lastName} onChange={setLastName} />
      </div>
      <TextField label={t(`${ns}.email`)} type="email" value={email} onChange={setEmail} />

      {branches && (
        <BranchPicker
          names={branches.names}
          selected={branch}
          onChange={setBranch}
          legend={t("teachers.branch")}
          warning={t("teachers.branchWarning")}
          className="grid-cols-2 sm:grid-cols-3"
        />
      )}

      <TextField label={t(`${ns}.aboutMe`)} multiline value={aboutMe} onChange={setAboutMe} />

      <div className="flex gap-3 pt-2">
        <button
          type="button"
          onClick={onCancel}
          disabled={saving}
          className="flex-1 py-2.5 px-4 bg-muted text-muted-foreground text-sm font-medium hover:bg-muted/80 rounded-md transition-colors disabled:opacity-60"
        >
          {t(`${ns}.cancel`)}
        </button>
        <button
          type="button"
          onClick={save}
          disabled={saving || uploading}
          className="flex-1 py-2.5 px-4 bg-foreground text-background text-sm font-medium hover:opacity-90 rounded-md transition-opacity disabled:opacity-60"
        >
          {saving ? t(`${ns}.saving`) : t(`${ns}.save`)}
        </button>
      </div>
    </div>
  );
}
