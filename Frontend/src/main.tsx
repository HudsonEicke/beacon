// first, so Zod is configured before any form schema is created
import './lib/zodConfig'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { Provider } from 'react-redux'
import { store } from './store/store'
import { injectStore } from './services/api'
import { restoreSession } from './store/authSlice'
import { TooltipProvider } from '@/components/ui/tooltip'
import './index.css'
import App from './App.tsx'

injectStore(store)

// tokens were kept in localStorage before they moved to memory and an HttpOnly cookie
localStorage.removeItem('accessToken')
localStorage.removeItem('refreshToken')
store.dispatch(restoreSession())

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <Provider store={store}>
      <TooltipProvider>
        <App />
      </TooltipProvider>
    </Provider>
  </StrictMode>,
)
