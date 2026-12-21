export interface RecentStudent {
  id: string
  studentCode: string
  fullName: string
  programCode: string
  programName: string
  enrollmentDate: string
  isActive: boolean
  createdAt: string
}

export interface RecentCredentialActivity {
  auditId: string
  action: string
  credentialId: string | null
  credentialNumber: string | null
  actorFullName: string | null
  actorEmail: string | null
  timestamp: string
}

export interface ProgramDistribution {
  programId: string
  programCode: string
  programName: string
  studentCount: number
}

export interface DashboardSummary {
  totalStudents: number
  activeStudents: number
  activeCredentials: number
  expiredCredentials: number
  suspendedCredentials: number
  recentStudents: RecentStudent[]
  recentCredentialActivity: RecentCredentialActivity[]
  programDistribution: ProgramDistribution[]
}
