export type UserRole = 'Admin' | 'Registrar' | 'Verifier'

export interface CurrentUser {
  id: string
  email: string
  fullName: string
  role: UserRole
}

export interface InstitutionSettings {
  institutionName: string
  hasLogo: boolean
  logoUrl: string | null
  verificationInstructions: string
  defaultCredentialValidityMonths: number
  updatedAt: string
}

export interface InstitutionBranding {
  institutionName: string
  hasLogo: boolean
  logoUrl: string | null
  updatedAt: string
}

export interface UpdateInstitutionSettingsPayload {
  institutionName: string
  verificationInstructions: string
  defaultCredentialValidityMonths: number
}
