export interface AuditLogItem {
  id: string
  actorUserId: string | null
  actorFullName: string | null
  actorEmail: string | null
  action: string
  entityType: string
  entityId: string | null
  timestamp: string
  previousValues: string | null
  newValues: string | null
}

export interface AuditListQuery {
  action?: string
  entityType?: string
  actor?: string
  from?: string
  to?: string
  page?: number
  pageSize?: number
}
