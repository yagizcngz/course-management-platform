import { useState } from "react";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { Upload, Link2 } from "lucide-react";
import { API_BASE } from "@/lib/api";
import { readError, uploadHeaders } from "@/lib/auth";
import { initialsOf } from "@/lib/utils";
import { inputClass } from "./fields";
import { nsOf, type PersonKind } from "./types";

const modeButton = (active: boolean) =>
  `flex-1 flex items-center justify-center gap-1.5 py-2 text-xs font-medium rounded-md border transition-colors ${
    active ? "border-foreground bg-foreground/5" : "border-border hover:bg-foreground/5"
  }`;

/** Preview plus upload-or-link picker for a profile photo. */
export function PhotoField({
  kind,
  url,
  onUrl,
  name,
  uploading,
  onUploading,
}: {
  kind: PersonKind;
  url: string;
  onUrl: (url: string) => void;
  name: string;
  uploading: boolean;
  onUploading: (busy: boolean) => void;
}) {
  const { t } = useTranslation();
  const ns = nsOf(kind);
  const [mode, setMode] = useState<"upload" | "link">("upload");

  const upload = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const input = e.target;
    const file = input.files?.[0];
    if (!file) return;
    onUploading(true);
    try {
      const formData = new FormData();
      formData.append("file", file);
      const res = await fetch(`${API_BASE}/api/uploads/profile-picture`, {
        method: "POST",
        headers: uploadHeaders(),
        body: formData,
      });
      if (res.ok) {
        onUrl(`${API_BASE}${(await res.json()).url}`);
      } else if (kind === "student") {
        toast.error(t("students.errors.photoUploadFailed"));
      } else {
        toast.error(await readError(res, t("teachers.errors.updateFailed")));
      }
    } catch {
      toast.error(t(`${ns}.errors.serverError`));
    } finally {
      onUploading(false);
      input.value = "";
    }
  };

  return (
    <div className="flex flex-col items-center gap-3">
      {url ? (
        <img
          src={url.startsWith("http") || url.startsWith("data:") ? url : `${API_BASE}${url}`}
          alt={t("common.preview")}
          className="size-20 rounded-full object-cover border border-border"
        />
      ) : (
        <div className="size-20 rounded-full bg-primary text-primary-foreground flex items-center justify-center text-2xl font-mono uppercase">
          {initialsOf(name) || "?"}
        </div>
      )}

      <div className="flex gap-2 w-full">
        <button
          type="button"
          onClick={() => setMode("upload")}
          className={modeButton(mode === "upload")}
        >
          <Upload className="size-3.5" />
          {t(`${ns}.uploadFile`)}
        </button>
        <button
          type="button"
          onClick={() => setMode("link")}
          className={modeButton(mode === "link")}
        >
          <Link2 className="size-3.5" />
          {t(`${ns}.pasteLink`)}
        </button>
      </div>

      {mode === "upload" ? (
        <label className="w-full flex items-center justify-center gap-2 py-2 px-3 text-xs font-medium border border-dashed border-border rounded-md cursor-pointer hover:bg-foreground/5 focus-within:border-foreground transition-colors">
          {uploading ? t(`${ns}.uploading`) : t(`${ns}.chooseFromPc`)}
          <input
            type="file"
            accept="image/jpeg,image/png,image/gif,image/webp"
            className="sr-only"
            disabled={uploading}
            onChange={upload}
          />
        </label>
      ) : (
        <input
          type="text"
          value={url}
          onChange={(e) => onUrl(e.target.value)}
          aria-label={t(`${ns}.pasteLink`)}
          placeholder="https://ornek.com/fotograf.jpg"
          className={inputClass}
        />
      )}

      {url && (
        <button
          type="button"
          onClick={() => onUrl("")}
          className="text-2xs font-mono text-muted-foreground hover:text-destructive transition-colors"
        >
          {t(`${ns}.removePhoto`)}
        </button>
      )}
    </div>
  );
}
