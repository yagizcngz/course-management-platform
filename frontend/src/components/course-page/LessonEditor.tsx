import { useState, type FormEvent } from "react";
import { Upload } from "lucide-react";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Textarea } from "@/components/ui/textarea";
import { API_BASE } from "@/lib/api";
import { authHeaders, readError, uploadHeaders } from "@/lib/auth";
import { measureVideo } from "@/lib/videoDuration";

/** Adds a lesson (title, description, an uploaded video or a link) at the end of the course. */
export function LessonEditor({
  courseId,
  onChanged,
  nextOrder,
}: {
  courseId: number;
  onChanged: () => void;
  nextOrder: number;
}) {
  const { t } = useTranslation();
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [videoUrl, setVideoUrl] = useState("");
  const [file, setFile] = useState<File | null>(null);
  const [saving, setSaving] = useState(false);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    if (!title.trim()) return toast.error(t("lessons.titleRequired"));
    setSaving(true);
    try {
      let url = videoUrl.trim() || null;
      if (file) {
        const form = new FormData();
        form.append("file", file);
        const up = await fetch(`${API_BASE}/api/uploads/video`, {
          method: "POST",
          headers: uploadHeaders(),
          body: form,
        });
        if (!up.ok) throw new Error(await readError(up, t("lessons.uploadFailed")));
        url = (await up.json()).url;
      }
      // the catalogue filters by course length; a link that cannot be measured stays unknown
      // until a student first watches it
      const durationSeconds = file
        ? await measureVideo(file)
        : url
          ? await measureVideo(url)
          : null;
      const res = await fetch(`${API_BASE}/api/courses/${courseId}/lessons`, {
        method: "POST",
        headers: authHeaders(),
        body: JSON.stringify({
          title,
          description: description || null,
          videoUrl: url,
          order: nextOrder,
          durationSeconds,
        }),
      });
      if (!res.ok) throw new Error(await readError(res, t("lessons.saveFailed")));
      toast.success(t("lessons.added"));
      setTitle("");
      setDescription("");
      setVideoUrl("");
      setFile(null);
      onChanged();
    } catch (err) {
      toast.error((err as Error).message);
    } finally {
      setSaving(false);
    }
  };

  return (
    <Card>
      <CardContent className="p-6">
        <h2 className="text-xs font-semibold uppercase tracking-wide text-muted-foreground mb-4">
          {t("lessons.addLesson")}
        </h2>
        <form onSubmit={submit} className="space-y-3">
          <Input
            aria-label={t("lessons.lessonTitle")}
            placeholder={t("lessons.lessonTitle")}
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            required
          />
          <Textarea
            aria-label={t("lessons.lessonDescription")}
            placeholder={t("lessons.lessonDescription")}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            rows={3}
          />
          <div className="grid gap-3 sm:grid-cols-2">
            <label className="flex items-center gap-2 border border-dashed rounded-md px-3 py-2 text-sm cursor-pointer hover:bg-muted focus-within:ring-2 focus-within:ring-ring">
              <Upload className="size-4 shrink-0" aria-hidden="true" />
              <span className="truncate">{file ? file.name : t("lessons.chooseVideo")}</span>
              <input
                type="file"
                accept="video/mp4,video/webm"
                className="sr-only"
                onChange={(e) => setFile(e.target.files?.[0] ?? null)}
              />
            </label>
            <Input
              aria-label={t("lessons.videoUrl")}
              placeholder={t("lessons.videoUrl")}
              value={videoUrl}
              onChange={(e) => setVideoUrl(e.target.value)}
              disabled={!!file}
            />
          </div>
          <Button type="submit" disabled={saving}>
            {saving ? t("lessons.saving") : t("lessons.addLesson")}
          </Button>
        </form>
      </CardContent>
    </Card>
  );
}
