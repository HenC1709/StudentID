import { Navigate, Route, Routes } from 'react-router'
import { AuthProvider } from './context/AuthProvider'
import { useAuth } from './context/authContext'
import { LoginPage } from './features/auth/LoginPage'
import { InstitutionSettingsPage } from './features/settings/InstitutionSettingsPage'
import { AcademicProgramsPage } from './features/students/AcademicProgramsPage'
import { StudentDetailPage } from './features/students/StudentDetailPage'
import { StudentFormPage } from './features/students/StudentFormPage'
import { StudentsListPage } from './features/students/StudentsListPage'
import { HomePage } from './features/workspace/HomePage'
import { ModulePendingPage } from './features/workspace/ModulePendingPage'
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
            <Route path="/" element={<HomePage />} />
            <Route path="/students" element={<StudentsListPage />} />
            <Route path="/students/new" element={<StudentFormPage />} />
            <Route path="/students/:id" element={<StudentDetailPage />} />
            <Route path="/students/:id/edit" element={<StudentFormPage />} />
            <Route
              path="/credentials"
              element={
                <ModulePendingPage
                  title="Gestión de credenciales"
                  sprint="Sprint 4"
                  description="La emisión, renovación, suspensión y revocación de credenciales se implementará en el Sprint 4."
                />
              }
            />
            <Route
              path="/audit"
              element={
                <ModulePendingPage
                  title="Historial de auditoría"
                  sprint="Sprint 7"
                  description="La consulta filtrada de registros de auditoría se implementará en el Sprint 7."
                />
              }
            />
          </Route>

          <Route element={<ProtectedRoute allowedRoles={['Admin', 'Verifier']} />}>
            <Route
              path="/verify"
              element={
                <ModulePendingPage
                  title="Verificación de credenciales"
                  sprint="Sprint 5"
                  description="La verificación autenticada por QR y búsqueda manual se implementará en el Sprint 5."
                />
              }
            />
            <Route
              path="/verify/:verificationToken"
              element={
                <ModulePendingPage
                  title="Verificación de credencial"
                  sprint="Sprint 5"
                  description="Acceso verificado para personal autorizado (Verifier/Admin)."
                />
              }
            />
          </Route>

          <Route element={<ProtectedRoute allowedRoles={['Admin']} />}>
            <Route path="/students/programs" element={<AcademicProgramsPage />} />
            <Route
              path="/users"
              element={
                <ModulePendingPage
                  title="Gestión de usuarios"
                  sprint="Sprint 7"
                  description="La administración de cuentas y asignación de roles se implementará en el Sprint 7."
                />
              }
            />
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
