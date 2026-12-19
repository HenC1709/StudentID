export type CredentialEffectiveStatus =
  | 'Active'
  | 'Expired'
  | 'Suspended'
  | 'Revoked'
  | 'Superseded'

export interface CredentialRecord {
  id: string
  studentId: string
  studentCode: string
  studentFullName: string
  studentIsActive: boolean
  programCode: string
  programName: string
  credentialNumber: string
  issuedAt: string
  expiresAt: string
  status: 'Active' | 'Suspended' | 'Revoked' | 'Superseded'
  effectiveStatus: CredentialEffectiveStatus
  replacedByCredentialId: string | null
  replacedByCredentialNumber: string | null
  createdAt: string
}

export interface CredentialListQuery {
  search?: string
  effectiveStatus?: string
  currentOnly?: boolean
  page?: number
  pageSize?: number
}
