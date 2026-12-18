// Fetch wrapper: in-memory access token, HttpOnly refresh cookie, single-flight silent refresh,
// and RFC 7807 problem details mapped to ApiError.

const API_BASE = '/api/v1';

export class ApiError extends Error {
  readonly status: number;
  readonly fieldErrors: Record<string, string[]>;

  constructor(status: number, message: string, fieldErrors: Record<string, string[]> = {}) {
    super(message);
    this.status = status;
    this.fieldErrors = fieldErrors;
  }

  /** First error for a field (keys are matched case-insensitively). */
  field(name: string): string | undefined {
    const key = Object.keys(this.fieldErrors).find(k => k.toLowerCase() === name.toLowerCase());
    return key ? this.fieldErrors[key][0] : undefined;
  }
}

let accessToken: string | null = null;
let refreshInFlight: Promise<boolean> | null = null;
let onSessionLost: (() => void) | null = null;
let onTokenRefreshed: ((auth: unknown) => void) | null = null;

export const session = {
  setToken(token: string | null) {
    accessToken = token;
  },
  hasToken: () => accessToken !== null,
  onLost(handler: () => void) {
    onSessionLost = handler;
  },
  onRefreshed(handler: (auth: unknown) => void) {
    onTokenRefreshed = handler;
  },
};

/** Exchanges the HttpOnly refresh cookie for a new access token. Concurrent callers share one request. */
export function refreshSession(): Promise<boolean> {
  if (!refreshInFlight) {
    refreshInFlight = (async () => {
      try {
        const res = await fetch(`${API_BASE}/auth/refresh`, { method: 'POST', credentials: 'same-origin' });
        if (!res.ok) {
          accessToken = null;
          return false;
        }
        const body = await res.json();
        accessToken = body.accessToken;
        onTokenRefreshed?.(body);
        return true;
      } catch {
        return false;
      } finally {
        setTimeout(() => (refreshInFlight = null), 0);
      }
    })();
  }
  return refreshInFlight;
}

async function toError(res: Response): Promise<ApiError> {
  let message = res.status === 429 ? 'Too many requests. Please wait a moment and try again.' : `Request failed (${res.status}).`;
  let errors: Record<string, string[]> = {};
  try {
    const body = await res.json();
    if (body?.detail) message = body.detail;
    else if (body?.title) message = body.title;
    if (body?.errors && typeof body.errors === 'object') {
      errors = body.errors;
      const first = Object.values(errors)[0];
      if (res.status === 400 && Array.isArray(first) && first.length) message = String(first[0]);
    }
  } catch {
    /* non-JSON body */
  }
  return new ApiError(res.status, message, errors);
}

async function send(path: string, init: RequestInit, retry = true): Promise<Response> {
  const headers = new Headers(init.headers);
  if (accessToken) headers.set('Authorization', `Bearer ${accessToken}`);
  const res = await fetch(`${API_BASE}${path}`, { ...init, headers, credentials: 'same-origin' });

  if (res.status === 401 && retry && !path.startsWith('/auth/')) {
    if (await refreshSession()) return send(path, init, false);
    onSessionLost?.();
  }
  return res;
}

export async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const res = await send(path, init);
  if (!res.ok) throw await toError(res);
  if (res.status === 204) return undefined as T;
  const type = res.headers.get('content-type') ?? '';
  return (type.includes('json') ? await res.json() : undefined) as T;
}

export const http = {
  get: <T>(path: string) => request<T>(path),
  post: <T>(path: string, body?: unknown) =>
    request<T>(path, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body) }),
  put: <T>(path: string, body: unknown) => request<T>(path, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) }),
  patch: <T>(path: string, body: unknown) => request<T>(path, { method: 'PATCH', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) }),
  delete: <T>(path: string) => request<T>(path, { method: 'DELETE' }),
  upload: <T>(path: string, form: FormData) => request<T>(path, { method: 'POST', body: form }),
  async blob(path: string): Promise<Blob> {
    const res = await send(path, {});
    if (!res.ok) throw await toError(res);
    return res.blob();
  },
};

export function query(params: Record<string, string | number | boolean | null | undefined>): string {
  const q = new URLSearchParams();
  Object.entries(params).forEach(([k, v]) => {
    if (v !== undefined && v !== null && v !== '') q.set(k, String(v));
  });
  const s = q.toString();
  return s ? `?${s}` : '';
}
