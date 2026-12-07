import { Navigate, Route, Routes } from 'react-router-dom'
import { RequireAuth } from './auth'
import Layout from './Layout'
import LoginPage from './pages/LoginPage'
import DashboardPage from './pages/DashboardPage'
import AdminPage from './pages/AdminPage'
import ForbiddenPage from './pages/ForbiddenPage'
import SprintListPage from './pages/SprintListPage'
import SprintCreatePage from './pages/SprintCreatePage'
import SprintDetailsPage from './pages/SprintDetailsPage'

export default function App() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route
        element={
          <RequireAuth>
            <Layout />
          </RequireAuth>
        }
      >
        <Route path="/" element={<DashboardPage />} />
        <Route path="/sprint" element={
          <RequireAuth roles={['MEMBER', 'SCRUM_MASTER']}><SprintListPage /></RequireAuth>
        } />
        <Route path="/sprint/:id" element={
          <RequireAuth roles={['MEMBER', 'SCRUM_MASTER']}><SprintDetailsPage /></RequireAuth>
        } />
        <Route path="/planificare" element={
          <RequireAuth roles={['SCRUM_MASTER']}><SprintCreatePage /></RequireAuth>
        } />
        <Route
          path="/admin"
          element={
            <RequireAuth roles={['ADMIN']}>
              <AdminPage />
            </RequireAuth>
          }
        />
        <Route path="/acces-interzis" element={<ForbiddenPage />} />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  )
}
