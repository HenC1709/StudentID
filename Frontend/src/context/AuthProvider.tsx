import { useCallback, useEffect, useState, type ReactNode } from 'react'
import { fetchCurrentUser, loginRequest, logoutRequest } from '../services/api'
import type { CurrentUser } from '../types/auth'
import { AuthContext, type AuthStatus } from './authContext'

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<CurrentUser | null>(null)
  const [status, setStatus] = useState<AuthStatus>('loading')
  const [suppressReturnPath, setSuppressReturnPath] = useState(false)

  useEffect(() => {
    const controller = new AbortController()

    fetchCurrentUser(controller.signal)
      .then((currentUser) => {
        if (controller.signal.aborted) {
          return
        }
        setUser(currentUser)
        setStatus(currentUser ? 'authenticated' : 'unauthenticated')
      })
      .catch(() => {
        if (controller.signal.aborted) {
          return
        }
        setUser(null)
        setStatus('unauthenticated')
      })

    return () => controller.abort()
  }, [])

  const login = useCallback(async (email: string, password: string) => {
    const loggedInUser = await loginRequest(email, password)
    setSuppressReturnPath(false)
    setUser(loggedInUser)
    setStatus('authenticated')
    return loggedInUser
  }, [])

  const logout = useCallback(async () => {
    try {
      await logoutRequest()
    } finally {
      setSuppressReturnPath(true)
      setUser(null)
      setStatus('unauthenticated')
    }
  }, [])

  return (
    <AuthContext.Provider value={{ user, status, suppressReturnPath, login, logout }}>
      {children}
    </AuthContext.Provider>
  )
}
