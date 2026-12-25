import { Navigate, Route, Routes } from 'react-router'
import AppLayout from './pages/app/AppLayout.tsx'
import DayLayout from './pages/app/day/DayLayout.tsx'
import HandoffPage from './pages/app/handoff/HandoffPage.tsx'
import InboxPage from './pages/app/inbox/InboxPage.tsx'
import Tasks from './pages/app/tasks/Tasks.tsx'
import PlanPage from './pages/app/plan/PlanPage.tsx'
import ReportPage from './pages/app/report/ReportPage.tsx'
import ReportsPage from './pages/app/report/ReportsPage.tsx'
import AssistantGate from './pages/app/AssistantGate.tsx'
import SchedulePage from './pages/app/schedule/SchedulePage.tsx'
import SuppliesPage from './pages/app/supplies/SuppliesPage.tsx'
import OutboxPage from './pages/app/sync/OutboxPage.tsx'
import ChoosePatient from './pages/app/patients/ChoosePatient.tsx'
import CarePage from './pages/app/patient/CarePage.tsx'
import DataPage from './pages/app/patient/DataPage.tsx'
import FilePage from './pages/app/patient/FilePage.tsx'
import NewPatient from './pages/app/patient/NewPatient.tsx'
import AuthLayout from './pages/auth/AuthLayout.tsx'
import ForgotPassword from './pages/auth/ForgotPassword.tsx'
import InviteSignUp from './pages/auth/InviteSignUp.tsx'
import SignIn from './pages/auth/SignIn.tsx'
import SignUp from './pages/auth/SignUp.tsx'

export default function App() {
  return (
    <Routes>
      <Route element={<AuthLayout />}>
        <Route path="/entrar" element={<SignIn />} />
        <Route path="/cadastro" element={<SignUp />} />
        <Route path="/convite/:code" element={<InviteSignUp />} />
        <Route path="/esqueci-a-senha" element={<ForgotPassword />} />
      </Route>
      <Route element={<AppLayout />}>
        <Route path="/" element={<AssistantGate />} />
        <Route element={<DayLayout />}>
          <Route path="/tarefas" element={<Tasks />} />
          <Route path="/plano" element={<PlanPage />} />
        </Route>
        <Route path="/escala" element={<SchedulePage />} />
        <Route path="/caixa-de-entrada" element={<InboxPage />} />
        <Route path="/passagem-de-turno" element={<HandoffPage />} />
        <Route path="/relatorio" element={<ReportsPage />} />
        <Route path="/relatorio/:reportId" element={<ReportPage />} />
        <Route path="/reposicao" element={<SuppliesPage />} />
        <Route path="/envios" element={<OutboxPage />} />
        <Route path="/pacientes" element={<ChoosePatient />} />
        <Route path="/pacientes/novo" element={<NewPatient />} />
        <Route path="/ficha" element={<FilePage />} />
        <Route path="/ficha/dados" element={<DataPage />} />
        <Route path="/familia" element={<CarePage />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Route>
    </Routes>
  )
}
