// The user-facing message in an API error body; kept free of i18n so Node tests can load it.
// The API answers with ProblemDetails: validation errors in `errors`, every other message in `detail`. A bare
// ProblemDetails (only a generic English `title` such as "Not Found") has no message, so the caller's fallback is shown.
// Plain text and `{ message }` are still read for the snapshot demo and older responses.
export const errorBodyMessage = (text: string): string => {
  try {
    const data = JSON.parse(text);
    if (typeof data === "string") return data.trim();
    const firstFieldError = data?.errors ? Object.values(data.errors).flat()[0] : undefined;
    return String(firstFieldError || data?.detail || data?.error || data?.message || "").trim();
  } catch {
    return text.trim();
  }
};
