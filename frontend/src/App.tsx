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
import FeedbackPage from './pages/FeedbackPage'
import ResultsPage from './pages/ResultsPage'
import AppealsPage from './pages/AppealsPage'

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
        <Route path="/sprint/:id/feedback" element={
          <RequireAuth roles={['MEMBER']}><FeedbackPage /></RequireAuth>
        } />
        <Route path="/rezultate" element={
          <RequireAuth roles={['SCRUM_MASTER']}><ResultsPage /></RequireAuth>
        } />
        <Route path="/contestatii" element={
          <RequireAuth roles={['ADMIN']}><AppealsPage /></RequireAuth>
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
