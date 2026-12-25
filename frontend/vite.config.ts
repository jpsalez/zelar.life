import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [react()],
  // Em produção a API serve o front; em desenvolvimento, o Vite repassa.
  // `/r/{token}` é o link público do relatório, servido pela API.
  server: {
    proxy: {
      '/api': 'http://localhost:5080',
      '/r/': 'http://localhost:5080',
    },
  },
})
