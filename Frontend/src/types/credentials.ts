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

export interface CredentialCardPreview {
  credentialId: string
  studentId: string
  institutionName: string
  hasInstitutionLogo: boolean
  institutionLogoUrl: string | null
  verificationInstructions: string
  studentFirstName: string
  studentLastName: string
  studentCode: string
  programCode: string
  programName: string
  hasPhoto: boolean
  studentPhotoUrl: string | null
  credentialNumber: string
  issuedAt: string
  expiresAt: string
  status: 'Active' | 'Suspended' | 'Revoked' | 'Superseded'
  effectiveStatus: CredentialEffectiveStatus
  qrCodeUrl: string
  pdfDownloadUrl: string
  cardWidthMm: number
  cardHeightMm: number
}
