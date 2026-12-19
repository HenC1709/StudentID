import type { CurrentUser, InstitutionSettings } from '../types/auth'

export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
  }
}

let cachedCsrfToken: string | null = null

export function resetCsrfToken(): void {
  cachedCsrfToken = null
}

async function ensureCsrfToken(): Promise<string> {
  if (cachedCsrfToken) {
    return cachedCsrfToken
  }

  const response = await fetch('/api/auth/csrf', {
    method: 'GET',
    credentials: 'include',
    headers: { Accept: 'application/json' },
  })

  if (!response.ok) {
    throw new ApiError(response.status, 'No se pudo obtener el token de seguridad (CSRF).')
  }

  const data = (await response.json()) as { token?: string }
  if (!data.token) {
    throw new ApiError(500, 'Respuesta CSRF inválida del servidor.')
  }

  cachedCsrfToken = data.token
  return cachedCsrfToken
}

async function parseErrorMessage(response: Response): Promise<string> {
  try {
    const body = (await response.json()) as { error?: string; title?: string }
    if (body.error) {
      return body.error
    }
    if (body.title) {
      return body.title
    }
  } catch {
    // Non-JSON error body; fall through to status-based message.
  }

  if (response.status === 401) {
    return 'Sesión no iniciada o credenciales inválidas.'
  }
  if (response.status === 403) {
    return 'No tienes permisos para realizar esta acción.'
  }
  if (response.status === 429) {
    return 'Demasiados intentos. Espera un momento e inténtalo de nuevo.'
  }

  return `Error del servidor (HTTP ${response.status}).`
}

async function requestJson<T>(
  path: string,
  options: { method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'; body?: unknown; signal?: AbortSignal } = {},
): Promise<T> {
  const method = options.method ?? 'GET'
  const headers: Record<string, string> = { Accept: 'application/json' }

  if (method !== 'GET') {
    headers['X-CSRF-TOKEN'] = await ensureCsrfToken()
  }

  if (options.body !== undefined) {
    headers['Content-Type'] = 'application/json'
  }

  const response = await fetch(path, {
    method,
    credentials: 'include',
    headers,
    body: options.body !== undefined ? JSON.stringify(options.body) : undefined,
    signal: options.signal,
  })

  if (!response.ok) {
    if (response.status === 400) {
      resetCsrfToken()
    }
    throw new ApiError(response.status, await parseErrorMessage(response))
  }

  if (response.status === 204) {
    return undefined as T
  }

  return (await response.json()) as T
}

export async function fetchCurrentUser(signal?: AbortSignal): Promise<CurrentUser | null> {
  try {
    return await requestJson<CurrentUser>('/api/auth/me', { signal })
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) {
      return null
    }
    throw error
  }
}

export async function loginRequest(email: string, password: string): Promise<CurrentUser> {
  const user = await requestJson<CurrentUser>('/api/auth/login', {
    method: 'POST',
    body: { email, password },
  })
  resetCsrfToken()
  return user
}

export async function logoutRequest(): Promise<void> {
  await requestJson<void>('/api/auth/logout', { method: 'POST' })
  resetCsrfToken()
}

export function fetchInstitutionSettings(signal?: AbortSignal): Promise<InstitutionSettings> {
  return requestJson<InstitutionSettings>('/api/institution-settings', { signal })
}
