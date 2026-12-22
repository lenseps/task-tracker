import { ApiError } from '../api/client'
import { navigate } from '../app/navigation'
import { appState } from '../app/state'

export function redirectForExpiredSession(error: unknown): boolean {
  if (!(error instanceof ApiError) || error.status !== 401) return false
  appState.currentUser = null
  appState.authNotice = 'Your session has ended. Sign in to continue.'
  navigate('/login', true)
  return true
}
