import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// În dezvoltare, cererile către /api merg la API-ul pornit local (dotnet run).
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': 'http://localhost:5080',
    },
  },
})
