import { api } from '../api/client'
import { navigate } from './navigation'
import type { PageContext } from './page-context'
import { appState } from './state'
import { clearError, showError } from '../utils/dom'

export function bindLogout(context: PageContext, errorSelector: string): void {
  const button = context.root.querySelector<HTMLButtonElement>('#logout-button')
  if (!button) throw new Error('The workspace header is missing its logout button.')

  button.addEventListener('click', () => {
    const errorElement = context.root.querySelector<HTMLElement>(errorSelector)
    if (!errorElement) throw new Error(`Logout error container '${errorSelector}' was not found.`)

    button.disabled = true
    clearError(errorElement)
    void api.logout()
      .then(() => {
        appState.currentUser = null
        appState.authNotice = null
        navigate('/login', true)
      })
      .catch((error: unknown) => {
        if (!context.onSessionExpired(error)) showError(errorElement, error)
      })
      .finally(() => {
        if (button.isConnected) button.disabled = false
      })
  })
}
