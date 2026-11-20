import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    // In development, the browser only talks to this Vite server. Requests to /api/... are forwarded
    // to the API (started with `dotnet run --project TradeJobbook.Api --launch-profile http`), so the
    // browser sees a single origin and no CORS configuration is needed.
    proxy: {
      '/api': 'http://localhost:5287',
    },
  },
})
