import { useSyncExternalStore } from 'react'
import { Navigate, Route, Routes } from 'react-router'
import { isEmailHeld, subscribeEmailHeld } from './api/emailGate.ts'
import AppLayout from './pages/app/AppLayout.tsx'
import TalkLayer from './pages/app/assistant/TalkLayer.tsx'
import HandoffPage from './pages/app/handoff/HandoffPage.tsx'
import InboxPage from './pages/app/inbox/InboxPage.tsx'
import TasksPage from './pages/app/tasks/TasksPage.tsx'
import PlanPage from './pages/app/plan/PlanPage.tsx'
import ReportsPage from './pages/app/report/ReportsPage.tsx'
import AssistantGate from './pages/app/AssistantGate.tsx'
import SchedulePage from './pages/app/schedule/SchedulePage.tsx'
import SuppliesPage from './pages/app/supplies/SuppliesPage.tsx'
import SecurityPage from './pages/app/security/SecurityPage.tsx'
import OutboxPage from './pages/app/sync/OutboxPage.tsx'
import ChoosePatient from './pages/app/patients/ChoosePatient.tsx'
import CarePage from './pages/app/patient/CarePage.tsx'
import DataPage from './pages/app/patient/DataPage.tsx'
import FilePage from './pages/app/patient/FilePage.tsx'
import NewPatient from './pages/app/patient/NewPatient.tsx'
import AuthLayout from './pages/auth/AuthLayout.tsx'
import ConfirmEmail from './pages/auth/ConfirmEmail.tsx'
import ForgotPassword from './pages/auth/ForgotPassword.tsx'
import NewPassword from './pages/auth/NewPassword.tsx'
import InviteSignUp from './pages/auth/InviteSignUp.tsx'
import SignIn from './pages/auth/SignIn.tsx'
import SignUp from './pages/auth/SignUp.tsx'
import UnconfirmedEmail from './pages/auth/UnconfirmedEmail.tsx'
import Home from './pages/landing/Home.tsx'

export default function App() {
  const emailHeld = useSyncExternalStore(subscribeEmailHeld, isEmailHeld)
  // As chegadas por link de e-mail, que valem com ou sem a trava.
  const emailLinks = (
    <>
      <Route path="/confirmar-email" element={<ConfirmEmail />} />
      <Route path="/nova-senha" element={<NewPassword />} />
    </>
  )

  // Falta confirmar o e-mail: o endereço fica, e a tela volta quando confirmar.
  if (emailHeld) {
    return (
      <Routes>
        <Route element={<AuthLayout />}>
          {emailLinks}
          <Route path="*" element={<UnconfirmedEmail />} />
        </Route>
      </Routes>
    )
  }

  return (
    <Routes>
      <Route path="/" element={<Home />} />
      <Route path="/apresentacao" element={<Home />} />
      <Route element={<AuthLayout />}>
        <Route path="/entrar" element={<SignIn />} />
        <Route path="/cadastro" element={<SignUp />} />
        <Route path="/convite/:code" element={<InviteSignUp />} />
        <Route path="/esqueci-a-senha" element={<ForgotPassword />} />
        {emailLinks}
      </Route>
      <Route element={<AppLayout />}>
        <Route element={<TalkLayer />}>
          <Route path="/tarefas" element={<TasksPage />} />
          <Route path="/assistente" element={<AssistantGate />} />
          <Route path="/plano" element={<PlanPage />} />
          <Route path="/escala" element={<SchedulePage />} />
          <Route path="/caixa-de-entrada" element={<InboxPage />} />
          <Route path="/passagem-de-turno" element={<HandoffPage />} />
          <Route path="/relatorio/:reportId?" element={<ReportsPage />} />
          <Route path="/reposicao" element={<SuppliesPage />} />
          <Route path="/envios" element={<OutboxPage />} />
          <Route path="/seguranca" element={<SecurityPage />} />
          <Route path="/pacientes" element={<ChoosePatient />} />
          <Route path="/pacientes/novo" element={<NewPatient />} />
          <Route path="/ficha" element={<FilePage />} />
          <Route path="/ficha/dados" element={<DataPage />} />
          <Route path="/familia" element={<CarePage />} />
          <Route path="*" element={<Navigate to="/assistente" replace />} />
        </Route>
      </Route>
    </Routes>
  )
}
