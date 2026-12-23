import type {
  AdminUserDto,
  AiStatusDto,
  FeedbackDto,
  GuideMessageDto,
  HealthDto,
  LocalAssetDescriptor,
  MuseumDetailDto,
  MuseumSummaryDto,
  ShareLinkResponse,
  UserDto,
} from '../types/api';

let cachedCsrfToken: string | null = null;

export class ApiError extends Error {
  status: number;
  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

export async function ensureCsrfToken(force = false): Promise<string> {
  if (cachedCsrfToken && !force) return cachedCsrfToken;
  const resp = await fetch('/api/auth/csrf', { credentials: 'include' });
  if (!resp.ok) throw new ApiError(resp.status, 'Impossible de récupérer le jeton CSRF.');
  const data = (await resp.json()) as { token: string };
  cachedCsrfToken = data.token;
  return cachedCsrfToken;
}

export function clearCsrfToken(): void {
  cachedCsrfToken = null;
}

async function request<T>(path: string, options: RequestInit = {}, needsCsrf = false): Promise<T> {
  const headers = new Headers(options.headers);
  if (options.body && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }
  if (needsCsrf) {
    const token = await ensureCsrfToken();
    headers.set('X-CSRF-TOKEN', token);
  }

  let resp = await fetch(path, {
    ...options,
    headers,
    credentials: 'include',
  });

  // If CSRF cookie rotated after login/logout, retry once with a fresh token
  if (needsCsrf && resp.status === 400) {
    const freshToken = await ensureCsrfToken(true);
    headers.set('X-CSRF-TOKEN', freshToken);
    resp = await fetch(path, { ...options, headers, credentials: 'include' });
  }

  if (resp.status === 204) {
    return undefined as T;
  }

  const text = await resp.text();
  let payload: unknown = null;
  try {
    payload = text ? JSON.parse(text) : null;
  } catch {
    payload = text;
  }

  if (!resp.ok) {
    const msg =
      typeof payload === 'object' && payload !== null && 'error' in payload
        ? String((payload as { error: string }).error)
        : resp.status === 401
          ? 'Authentification requise.'
          : resp.status === 403
            ? 'Accès refusé.'
            : `Erreur HTTP ${resp.status}.`;
    throw new ApiError(resp.status, msg);
  }

  return payload as T;
}

export const api = {
  health: () => request<HealthDto>('/api/health'),
  assets: () => request<LocalAssetDescriptor[]>('/api/assets'),

  me: () => request<UserDto>('/api/auth/me'),
  login: async (email: string, password: string) => {
    const user = await request<UserDto>('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password }),
    });
    clearCsrfToken();
    await ensureCsrfToken(true);
    return user;
  },
  register: async (email: string, password: string, displayName: string) => {
    const user = await request<UserDto>('/api/auth/register', {
      method: 'POST',
      body: JSON.stringify({ email, password, displayName }),
    });
    clearCsrfToken();
    await ensureCsrfToken(true);
    return user;
  },
  logout: async () => {
    await request('/api/auth/logout', { method: 'POST' }, true);
    clearCsrfToken();
  },

  publicMuseums: () => request<MuseumSummaryDto[]>('/api/museums/public'),
  myMuseums: () => request<MuseumSummaryDto[]>('/api/museums'),
  getMuseum: (id: string) => request<MuseumDetailDto>(`/api/museums/${id}`),
  createMuseum: (topic: string, roomCount: number, idempotencyKey: string) =>
    request<MuseumDetailDto>('/api/museums', {
      method: 'POST',
      headers: { 'Idempotency-Key': idempotencyKey },
      body: JSON.stringify({ topic, roomCount, idempotencyKey }),
    }, true),
  renameMuseum: (id: string, title: string) =>
    request<{ id: string; title: string }>(`/api/museums/${id}`, {
      method: 'PATCH',
      body: JSON.stringify({ title }),
    }, true),
  deleteMuseum: (id: string) =>
    request<void>(`/api/museums/${id}`, { method: 'DELETE' }, true),
  resumeMuseum: (id: string) =>
    request<{ id: string; status: string; savedRooms: number }>(`/api/museums/${id}/resume`, {
      method: 'POST',
    }, true),
  shareMuseum: (id: string) =>
    request<ShareLinkResponse>(`/api/museums/${id}/share`, { method: 'POST' }, true),
  revokeShare: (id: string) =>
    request<{ message: string; visibility: string }>(`/api/museums/${id}/share`, { method: 'DELETE' }, true),
  getSharedMuseum: (token: string) => request<MuseumDetailDto>(`/api/shared/${encodeURIComponent(token)}`),

  guideHistory: (exhibitId: string) => request<GuideMessageDto[]>(`/api/exhibits/${exhibitId}/questions`),
  askGuide: (exhibitId: string, question: string) =>
    request<GuideMessageDto>(`/api/exhibits/${exhibitId}/questions`, {
      method: 'POST',
      body: JSON.stringify({ question }),
    }, true),

  sendFeedback: (payload: { museumId: string; exhibitId?: string | null; isHelpful: boolean; reason?: string; comment?: string }) =>
    request<{ id: string; message: string }>('/api/feedback', {
      method: 'POST',
      body: JSON.stringify(payload),
    }, true),

  adminAiStatus: () => request<AiStatusDto>('/api/admin/ai-status'),
  adminUpdateAiConfig: (payload: { activeModel: string; fallbackModel?: string; activePromptVersion: string }) =>
    request('/api/admin/ai-config', { method: 'PUT', body: JSON.stringify(payload) }, true),
  adminRollbackAiConfig: () =>
    request('/api/admin/ai-config/rollback', { method: 'POST' }, true),
  adminUsers: () => request<AdminUserDto[]>('/api/admin/users'),
  adminUpdateUser: (id: string, payload: { isActive?: boolean; dailyQuota?: number }) =>
    request(`/api/admin/users/${id}`, { method: 'PATCH', body: JSON.stringify(payload) }, true),
  adminFeedback: () => request<FeedbackDto[]>('/api/admin/feedback'),
  adminUpdateFeedback: (id: string, status: string) =>
    request(`/api/admin/feedback/${id}`, { method: 'PATCH', body: JSON.stringify({ status }) }, true),
};
