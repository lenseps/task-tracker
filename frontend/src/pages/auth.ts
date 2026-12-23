import { api, ApiError } from '../api/client'
import { app } from '../app/root'
import { navigate } from '../app/navigation'
import { appState } from '../app/state'
import { clearError, showError } from '../utils/dom'
import loginTemplate from '../templates/auth/login.html?raw'
import registrationTemplate from '../templates/auth/register.html?raw'

export function renderLogin(): void {
  app.innerHTML = loginTemplate
  const form = app.querySelector<HTMLFormElement>('#login-form')
  const error = app.querySelector<HTMLElement>('#form-error')
  const notice = app.querySelector<HTMLElement>('#auth-notice')
  if (!form || !error || !notice) throw new Error('The login template is incomplete.')
  notice.textContent = appState.authNotice ?? ''
  notice.hidden = !appState.authNotice

  form.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!form.reportValidity()) return
    clearError(error)
    const values = new FormData(form)
    const email = String(values.get('email') ?? '').trim()
    const password = String(values.get('password') ?? '')
    const submit = form.querySelector<HTMLButtonElement>('button[type="submit"]')
    if (submit) submit.disabled = true

    void api.login(email, password)
      .then((user) => {
        appState.currentUser = user
        appState.authNotice = null
        navigate('/teams', true)
      })
      .catch((requestError: unknown) => showError(error, requestError))
      .finally(() => {
        if (submit?.isConnected) submit.disabled = false
      })
  })
}

export function renderRegistration(): void {
  app.innerHTML = registrationTemplate
  const form = app.querySelector<HTMLFormElement>('#register-form')
  const error = app.querySelector<HTMLElement>('#form-error')
  if (!form || !error) throw new Error('The registration template is incomplete.')

  form.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!form.reportValidity()) return
    clearError(error)
    const values = new FormData(form)
    const email = String(values.get('email') ?? '').trim()
    const userName = String(values.get('userName') ?? '').trim()
    const password = String(values.get('password') ?? '')
    const confirmPassword = String(values.get('confirmPassword') ?? '')
    if (password !== confirmPassword) {
      showError(error, new Error('The passwords do not match.'))
      form.querySelector<HTMLInputElement>('input[name="confirmPassword"]')?.focus()
      return
    }

    const submit = form.querySelector<HTMLButtonElement>('button[type="submit"]')
    if (submit) submit.disabled = true
    void api.register(email, userName, password)
      .then(async () => {
        try {
          appState.currentUser = await api.login(email, password)
          appState.authNotice = null
          navigate('/teams', true)
        } catch (loginError) {
          appState.currentUser = null
          appState.authNotice = `Your account was created, but automatic sign-in failed. ${messageFor(loginError)}`
          navigate('/login', true)
        }
      })
      .catch((requestError: unknown) => showError(error, requestError))
      .finally(() => {
        if (submit?.isConnected) submit.disabled = false
      })
  })
}

function messageFor(error: unknown): string {
  if (error instanceof ApiError) return error.message
  if (error instanceof Error) return error.message
  return 'Please sign in with your new account.'
}
