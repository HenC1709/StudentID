import { Navigate, Route, Routes } from 'react-router'
import { AuthProvider } from './context/AuthProvider'
import { useAuth } from './context/authContext'
import { AuditHistoryPage } from './features/audit/AuditHistoryPage'
import { LoginPage } from './features/auth/LoginPage'
import { CredentialsListPage } from './features/credentials/CredentialsListPage'
import { IdCardStudioPage } from './features/credentials/IdCardStudioPage'
import { DashboardPage } from './features/dashboard/DashboardPage'
import { InstitutionSettingsPage } from './features/settings/InstitutionSettingsPage'
import { AcademicProgramsPage } from './features/students/AcademicProgramsPage'
import { StudentDetailPage } from './features/students/StudentDetailPage'
import { StudentFormPage } from './features/students/StudentFormPage'
import { StudentsListPage } from './features/students/StudentsListPage'
import { ManualVerifyPage } from './features/verification/ManualVerifyPage'
import { VerifyCredentialPage } from './features/verification/VerifyCredentialPage'
import { UsersPage } from './features/users/UsersPage'
import { AppLayout } from './layouts/AppLayout'
import { getDefaultRouteForRole } from './routes/navigation'
import { ProtectedRoute } from './routes/ProtectedRoute'

function FallbackRedirect() {
  const { status, user } = useAuth()
  if (status === 'loading') {
    return null
  }
  if (!user) {
    return <Navigate to="/login" replace />
  }
  return <Navigate to={getDefaultRouteForRole(user.role)} replace />
}

export function AppRoutes() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />

      <Route element={<ProtectedRoute />}>
        <Route element={<AppLayout />}>
          <Route element={<ProtectedRoute allowedRoles={['Admin', 'Registrar']} />}>
            <Route path="/" element={<DashboardPage />} />
            <Route path="/students" element={<StudentsListPage />} />
            <Route path="/students/new" element={<StudentFormPage />} />
            <Route path="/students/:id" element={<StudentDetailPage />} />
            <Route path="/students/:id/edit" element={<StudentFormPage />} />
            <Route path="/credentials" element={<CredentialsListPage />} />
            <Route path="/credentials/:id/card" element={<IdCardStudioPage />} />
            <Route path="/audit" element={<AuditHistoryPage />} />
          </Route>

          <Route element={<ProtectedRoute allowedRoles={['Admin', 'Verifier']} />}>
            <Route path="/verify" element={<ManualVerifyPage />} />
            <Route path="/verify/:verificationToken" element={<VerifyCredentialPage />} />
          </Route>

          <Route element={<ProtectedRoute allowedRoles={['Admin']} />}>
            <Route path="/students/programs" element={<AcademicProgramsPage />} />
            <Route path="/users" element={<UsersPage />} />
            <Route path="/settings" element={<InstitutionSettingsPage />} />
          </Route>
        </Route>
      </Route>

      <Route path="*" element={<FallbackRedirect />} />
    </Routes>
  )
}

export default function App() {
  return (
    <AuthProvider>
      <AppRoutes />
    </AuthProvider>
  )
}
