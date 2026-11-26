// Login message when the API sends none (the rate limiter's 429 has an empty body); kept free of i18n so Node tests can load it.
export const loginFailureKey = (status: number) =>
  status === 401
    ? "login.invalidCredentials"
    : status === 429
      ? "login.tooManyRequests"
      : "backendErrors.unexpected";

// The API keeps the sign-up code through any other failed check (a taken username, a short bio); a wrong, expired or
// locked code is the one failure where it is gone. Decided on the server's own text, not on a translation of it.
export const keepsSignupCode = (status: number, apiText: string) =>
  status === 400 && !/doğrulama kodu|kod denemesi/i.test(apiText);
