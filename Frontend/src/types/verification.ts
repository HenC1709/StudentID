export type VerificationOutcome =
  | 'valid'
  | 'expired'
  | 'suspended'
  | 'revoked'
  | 'student_inactive'
  | 'not_found'

export interface VerifiedCredential {
  firstName: string
  lastName: string
  studentCode: string
  institutionName: string
  programName: string
  credentialNumber: string
  status: 'Active' | 'Expired' | 'Suspended' | 'Revoked' | 'Superseded'
  expiresAt: string
  hasPhoto: boolean
  photoUrl: string | null
}

export interface VerificationResponse {
  outcome: VerificationOutcome
  isValid: boolean
  checkedAt: string
  credential: VerifiedCredential | null
}
