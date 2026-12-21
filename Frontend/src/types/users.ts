import type { UserRole } from './auth'

export interface UserListItem {
  id: string
  email: string
  fullName: string
  role: UserRole
  isActive: boolean
  createdAt: string
}

export interface CreateUserPayload {
  email: string
  fullName: string
  password: string
  role: UserRole
}
