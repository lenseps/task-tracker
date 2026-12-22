import type { UserResponse } from '../api/types'

export interface AppState {
  currentUser: UserResponse | null
  sessionInitialized: boolean
  sessionError: unknown
  authNotice: string | null
  renderVersion: number
}

export const appState: AppState = {
  currentUser: null,
  sessionInitialized: false,
  sessionError: null,
  authNotice: null,
  renderVersion: 0,
}
