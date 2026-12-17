import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { createTheme, MantineProvider } from '@mantine/core'
import '@mantine/core/styles.css'
import './App.css'
import App from './App.tsx'

const theme = createTheme({
  primaryColor: 'green',
  fontFamily: 'Segoe UI, Tahoma, Geneva, Verdana, sans-serif',
})

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <MantineProvider theme={theme}>
      <App />
    </MantineProvider>
  </StrictMode>,
)
