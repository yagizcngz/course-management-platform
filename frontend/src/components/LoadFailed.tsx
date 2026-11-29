import { useTranslation } from "react-i18next";

/** A list that failed to load says so instead of looking empty. */
export function LoadFailed({ message }: { message?: string }) {
  const { t } = useTranslation();
  return (
    <p role="alert" className="text-sm text-destructive">
      {message ?? t("common.loadFailed")}
    </p>
  );
}
