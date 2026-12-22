import type { AuditListQuery, AuditLogItem } from '../types/audit'
import type {
  CurrentUser,
  InstitutionBranding,
  InstitutionSettings,
  UpdateInstitutionSettingsPayload,
  UserRole,
} from '../types/auth'
import type {
  CredentialCardPreview,
  CredentialListQuery,
  CredentialRecord,
} from '../types/credentials'
import type { DashboardSummary } from '../types/dashboard'
import type {
  AcademicProgram,
  PagedResponse,
  StudentDetail,
  StudentFormPayload,
  StudentListItem,
  StudentListQuery,
} from '../types/students'
import type { CreateUserPayload, UserListItem } from '../types/users'
import type { VerificationResponse } from '../types/verification'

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

export const INSTITUTION_BRANDING_EVENT = 'institution-branding-updated'

export function fetchInstitutionBranding(signal?: AbortSignal): Promise<InstitutionBranding> {
  return requestJson<InstitutionBranding>('/api/institution-settings/branding', { signal })
}

export function notifyInstitutionBrandingUpdated(branding: InstitutionBranding): void {
  window.dispatchEvent(new CustomEvent<InstitutionBranding>(INSTITUTION_BRANDING_EVENT, { detail: branding }))
}

export function updateInstitutionSettings(
  payload: UpdateInstitutionSettingsPayload,
): Promise<InstitutionSettings> {
  return requestJson<InstitutionSettings>('/api/institution-settings', {
    method: 'PUT',
    body: payload,
  })
}

export async function uploadInstitutionLogo(file: File): Promise<InstitutionSettings> {
  const csrfToken = await ensureCsrfToken()
  const formData = new FormData()
  formData.append('file', file)

  const response = await fetch('/api/institution-settings/logo', {
    method: 'POST',
    credentials: 'include',
    headers: {
      Accept: 'application/json',
      'X-CSRF-TOKEN': csrfToken,
    },
    body: formData,
  })

  if (!response.ok) {
    if (response.status === 400) {
      resetCsrfToken()
    }
    throw new ApiError(response.status, await parseErrorMessage(response))
  }

  return (await response.json()) as InstitutionSettings
}

export function listUsers(signal?: AbortSignal): Promise<UserListItem[]> {
  return requestJson<UserListItem[]>('/api/users', { signal })
}

export function createUser(payload: CreateUserPayload): Promise<UserListItem> {
  return requestJson<UserListItem>('/api/users', { method: 'POST', body: payload })
}

export function updateUserRole(id: string, role: UserRole): Promise<UserListItem> {
  return requestJson<UserListItem>(`/api/users/${id}/role`, { method: 'PUT', body: { role } })
}

export function updateUserStatus(id: string, isActive: boolean): Promise<UserListItem> {
  return requestJson<UserListItem>(`/api/users/${id}/status`, {
    method: 'PUT',
    body: { isActive },
  })
}

export function listPrograms(activeOnly = false, signal?: AbortSignal): Promise<AcademicProgram[]> {
  const qs = activeOnly ? '?activeOnly=true' : ''
  return requestJson<AcademicProgram[]>(`/api/programs${qs}`, { signal })
}

export function createProgram(payload: { code: string; name: string }): Promise<AcademicProgram> {
  return requestJson<AcademicProgram>('/api/programs', { method: 'POST', body: payload })
}

export function updateProgram(
  id: string,
  payload: { code: string; name: string; isActive: boolean },
): Promise<AcademicProgram> {
  return requestJson<AcademicProgram>(`/api/programs/${id}`, { method: 'PUT', body: payload })
}

export function listStudents(
  query: StudentListQuery,
  signal?: AbortSignal,
): Promise<PagedResponse<StudentListItem>> {
  const params = new URLSearchParams()
  if (query.search?.trim()) params.set('search', query.search.trim())
  if (query.programId) params.set('programId', query.programId)
  if (query.credentialStatus) params.set('credentialStatus', query.credentialStatus)
  if (query.isActive === 'true' || query.isActive === 'false') params.set('isActive', query.isActive)
  if (query.page && query.page > 1) params.set('page', String(query.page))
  if (query.pageSize) params.set('pageSize', String(query.pageSize))

  const qs = params.toString()
  return requestJson<PagedResponse<StudentListItem>>(`/api/students${qs ? `?${qs}` : ''}`, { signal })
}

export function getStudent(id: string, signal?: AbortSignal): Promise<StudentDetail> {
  return requestJson<StudentDetail>(`/api/students/${id}`, { signal })
}

export function createStudent(payload: StudentFormPayload): Promise<StudentDetail> {
  return requestJson<StudentDetail>('/api/students', { method: 'POST', body: payload })
}

export function updateStudent(id: string, payload: StudentFormPayload): Promise<StudentDetail> {
  return requestJson<StudentDetail>(`/api/students/${id}`, { method: 'PUT', body: payload })
}

export function deactivateStudent(id: string): Promise<StudentDetail> {
  return requestJson<StudentDetail>(`/api/students/${id}/deactivate`, { method: 'POST' })
}

export async function uploadStudentPhoto(id: string, file: File): Promise<StudentDetail> {
  const csrfToken = await ensureCsrfToken()
  const formData = new FormData()
  formData.append('file', file)

  const response = await fetch(`/api/students/${id}/photo`, {
    method: 'POST',
    credentials: 'include',
    headers: {
      Accept: 'application/json',
      'X-CSRF-TOKEN': csrfToken,
    },
    body: formData,
  })

  if (!response.ok) {
    if (response.status === 400) {
      resetCsrfToken()
    }
    throw new ApiError(response.status, await parseErrorMessage(response))
  }

  return (await response.json()) as StudentDetail
}

export function listCredentials(
  query: CredentialListQuery,
  signal?: AbortSignal,
): Promise<PagedResponse<CredentialRecord>> {
  const params = new URLSearchParams()
  if (query.search?.trim()) params.set('search', query.search.trim())
  if (query.effectiveStatus) params.set('effectiveStatus', query.effectiveStatus)
  if (query.currentOnly) params.set('currentOnly', 'true')
  if (query.page && query.page > 1) params.set('page', String(query.page))
  if (query.pageSize) params.set('pageSize', String(query.pageSize))

  const qs = params.toString()
  return requestJson<PagedResponse<CredentialRecord>>(`/api/credentials${qs ? `?${qs}` : ''}`, { signal })
}

export function listStudentCredentials(
  studentId: string,
  signal?: AbortSignal,
): Promise<CredentialRecord[]> {
  return requestJson<CredentialRecord[]>(`/api/students/${studentId}/credentials`, { signal })
}

export function issueCredential(payload: {
  studentId: string
  expiresAt?: string | null
}): Promise<CredentialRecord> {
  return requestJson<CredentialRecord>('/api/credentials', { method: 'POST', body: payload })
}

export function renewCredential(
  id: string,
  payload?: { expiresAt?: string | null },
): Promise<CredentialRecord> {
  return requestJson<CredentialRecord>(`/api/credentials/${id}/renew`, {
    method: 'POST',
    body: payload ?? {},
  })
}

export function suspendCredential(id: string): Promise<CredentialRecord> {
  return requestJson<CredentialRecord>(`/api/credentials/${id}/suspend`, { method: 'POST' })
}

export function reactivateCredential(id: string): Promise<CredentialRecord> {
  return requestJson<CredentialRecord>(`/api/credentials/${id}/reactivate`, { method: 'POST' })
}

export function revokeCredential(id: string): Promise<CredentialRecord> {
  return requestJson<CredentialRecord>(`/api/credentials/${id}/revoke`, { method: 'POST' })
}

export function getCredentialCard(
  id: string,
  signal?: AbortSignal,
): Promise<CredentialCardPreview> {
  return requestJson<CredentialCardPreview>(`/api/credentials/${id}/card`, { signal })
}

export async function downloadCredentialPdf(
  id: string,
  fallbackFileName: string,
): Promise<{ blob: Blob; fileName: string }> {
  const response = await fetch(`/api/credentials/${id}/pdf`, {
    method: 'GET',
    credentials: 'include',
    headers: { Accept: 'application/pdf' },
  })

  if (!response.ok) {
    throw new ApiError(response.status, await parseErrorMessage(response))
  }

  const disposition = response.headers.get('Content-Disposition') ?? ''
  const match = disposition.match(/filename="?([^";]+)"?/i)
  const fileName = match?.[1] ?? fallbackFileName
  const blob = await response.blob()
  return { blob, fileName }
}

export function verifyCredentialByToken(
  verificationToken: string,
  signal?: AbortSignal,
): Promise<VerificationResponse> {
  return requestJson<VerificationResponse>(
    `/api/verify/${encodeURIComponent(verificationToken.trim())}`,
    { signal },
  )
}

export function verifyCredentialByNumber(
  credentialNumber: string,
  signal?: AbortSignal,
): Promise<VerificationResponse> {
  return requestJson<VerificationResponse>(
    `/api/verify/by-number/${encodeURIComponent(credentialNumber.trim())}`,
    { signal },
  )
}

export function getDashboard(signal?: AbortSignal): Promise<DashboardSummary> {
  return requestJson<DashboardSummary>('/api/dashboard', { signal })
}

export function listAuditLogs(
  query: AuditListQuery,
  signal?: AbortSignal,
): Promise<PagedResponse<AuditLogItem>> {
  const params = new URLSearchParams()
  if (query.action) params.set('action', query.action)
  if (query.entityType) params.set('entityType', query.entityType)
  if (query.actor?.trim()) params.set('actor', query.actor.trim())
  if (query.from) params.set('from', `${query.from}T00:00:00.000Z`)
  if (query.to) params.set('to', `${query.to}T23:59:59.999Z`)
  if (query.page && query.page > 1) params.set('page', String(query.page))
  if (query.pageSize) params.set('pageSize', String(query.pageSize))

  const qs = params.toString()
  return requestJson<PagedResponse<AuditLogItem>>(`/api/audit${qs ? `?${qs}` : ''}`, { signal })
}
