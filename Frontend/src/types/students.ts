export interface AcademicProgram {
  id: string
  code: string
  name: string
  isActive: boolean
  createdAt: string
  updatedAt: string
}

export type CredentialStatusValue = 'Active' | 'Expired' | 'Suspended' | 'Revoked' | 'None'

export interface StudentListItem {
  id: string
  studentCode: string
  firstName: string
  lastName: string
  documentNumber: string
  email: string
  phone: string | null
  hasPhoto: boolean
  photoUrl: string | null
  programId: string
  programCode: string
  programName: string
  enrollmentDate: string
  isActive: boolean
  deactivatedAt: string | null
  currentCredentialStatus: CredentialStatusValue
}

export interface StudentDetail extends StudentListItem {
  createdAt: string
  updatedAt: string
}

export interface StudentFormPayload {
  firstName: string
  lastName: string
  documentNumber: string
  email: string
  phone: string | null
  programId: string
  enrollmentDate: string
}

export interface PagedResponse<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface StudentListQuery {
  search?: string
  programId?: string
  credentialStatus?: string
  isActive?: '' | 'true' | 'false'
  page?: number
  pageSize?: number
}
