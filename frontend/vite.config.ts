import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: { proxy: Object.fromEntries(
    ['/visitor/api', '/api', '/Identity', '/Admin', '/Tutor', '/Student', '/css', '/js', '/lib', '/images', '/LOTAWeb.styles.css']
      .map(path => [path, 'http://localhost:5002']),
  ) },
})
