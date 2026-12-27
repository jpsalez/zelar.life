import { useIsDesktop } from './useIsDesktop.ts'

// Onde o app abre depois de entrar: no celular e no tablet, escolhe-se antes
// quem atender ou olhar.
export const useHomePath = () => (useIsDesktop() ? '/assistente' : '/pacientes')
