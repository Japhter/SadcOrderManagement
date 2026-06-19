const BASE_URL = '/api';

async function request<T>(
  path: string,
  options?: RequestInit,
  idempotencyKey?: string,
): Promise<T> {
  const headers: Record<string, string> = {
    'Content-Type': 'application/json',
    ...(options?.headers as Record<string, string>),
  };

  if (idempotencyKey) {
    headers['Idempotency-Key'] = idempotencyKey;
  }

  const response = await fetch(`${BASE_URL}${path}`, {
    ...options,
    headers,
  });

  if (!response.ok) {
    const body = await response.json().catch(() => ({ error: response.statusText }));
    throw new Error((body as { error?: string }).error ?? response.statusText);
  }

  if (response.status === 204) return undefined as unknown as T;

  return response.json() as Promise<T>;
}

export const apiClient = {
  get: <T>(path: string) => request<T>(path),
  post: <T>(path: string, body: unknown, idempotencyKey?: string) =>
    request<T>(path, { method: 'POST', body: JSON.stringify(body) }, idempotencyKey),
  put: <T>(path: string, body: unknown, idempotencyKey?: string) =>
    request<T>(path, { method: 'PUT', body: JSON.stringify(body) }, idempotencyKey),
};
