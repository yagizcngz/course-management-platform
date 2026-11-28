import { translateBackendError } from "./errorTranslator";
// JWT decoding and role checks in one place. Backend roles: "User" (student), "Teacher", "Admin".
const ROLE_CLAIM = "http://schemas.microsoft.com/ws/2008/06/identity/claims/role";

export { parseJwt, isTokenExpired } from "./jwt";
import { parseJwt } from "./jwt";

export const getToken = () =>
  typeof window === "undefined" ? null : localStorage.getItem("jwt_token");

/** Local sign-out: every key tied to the signed-in account (preferences such as theme or language stay). */
export const clearSession = () =>
  ["jwt_token", "username", "user_profile"].forEach((key) => localStorage.removeItem(key));

/** Only the token, for FormData uploads (the browser sets their Content-Type). */
export const uploadHeaders = (): Record<string, string> => {
  const token = getToken();
  return token ? { Authorization: `Bearer ${token}` } : {};
};

export const authHeaders = (): Record<string, string> => ({
  ...uploadHeaders(),
  "Content-Type": "application/json",
});

// Backend error body can be plain text, { error } / { message }, or validation error ({ errors: { Alan: [..] } })
// ; message is translated to UI language
export const readError = async (res: Response, fallback: string) => {
  const text = await res.text().catch(() => "");
  let message = text;
  try {
    const data = JSON.parse(text);
    const firstFieldError = data?.errors ? Object.values(data.errors).flat()[0] : undefined;
    message =
      typeof data === "string"
        ? data
        : String(firstFieldError || data?.error || data?.message || data?.title || "");
  } catch {
    // plain-text body
  }
  return message.trim() ? translateBackendError(message.trim()) : fallback;
};

export const getRoleFromToken = (token = getToken()): string => {
  if (!token) return "";
  const payload = parseJwt(token);
  return String(payload?.[ROLE_CLAIM] || payload?.role || "");
};

export const isAdminRole = (role?: string | null) => {
  const r = (role || "").toLowerCase();
  return r === "admin" || r === "superadmin";
};

export const isTeacherRole = (role?: string | null) => {
  const r = (role || "").toLowerCase();
  return r === "teacher" || r === "eğitmen";
};

export const isStudentRole = (role?: string | null) => {
  const r = (role || "").toLowerCase();
  return r === "user" || r === "student" || r === "öğrenci";
};
