export type UserRole = 'Admin' | 'Registrar' | 'Verifier'

export interface CurrentUser {
  id: string
  email: string
  fullName: string
  role: UserRole
}

export interface InstitutionSettings {
  institutionName: string
  logoPath: string | null
  verificationInstructions: string
  defaultCredentialValidityMonths: number
  updatedAt: string
}
