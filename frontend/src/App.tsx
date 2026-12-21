import { Route, Routes } from 'react-router'
import AppLayout from './pages/app/AppLayout.tsx'
import Tasks from './pages/app/tasks/Tasks.tsx'
import Assistant from './pages/app/assistant/Assistant.tsx'
import ComingSoon from './pages/app/ComingSoon.tsx'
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
        <Route path="/" element={<Assistant />} />
        <Route path="/tarefas" element={<Tasks />} />
        <Route path="*" element={<ComingSoon />} />
      </Route>
    </Routes>
  )
}
