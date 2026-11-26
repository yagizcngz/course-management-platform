// Token decoding without i18n or React, so Node tests can load it.
export const parseJwt = (token: string) => {
  try {
    const base64Url = token.split(".")[1];
    const base64 = base64Url.replace(/-/g, "+").replace(/_/g, "/");
    const jsonPayload = decodeURIComponent(
      atob(base64)
        .split("")
        .map((c) => "%" + ("00" + c.charCodeAt(0).toString(16)).slice(-2))
        .join(""),
    );
    return JSON.parse(jsonPayload);
  } catch {
    return null;
  }
};

/** True when the token cannot be read or its "exp" (UNIX seconds) has passed. */
export const isTokenExpired = (token: string, nowMs = Date.now()) => {
  const payload = parseJwt(token);
  return !payload?.exp || payload.exp < nowMs / 1000;
};
