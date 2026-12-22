import { api, ApiError } from '../api/client'
import { app } from '../app/root'
import { navigate } from '../app/navigation'
import { appState } from '../app/state'
import { clearError, escapeHtml, showError } from '../utils/dom'

export function renderLogin(): void {
  app.innerHTML = `
    <main class="auth-layout">
      <aside class="auth-aside">
        <a class="brand brand--light" href="/" data-route>
          <span class="brand-mark" aria-hidden="true">T</span>
          <span>TaskTracker</span>
        </a>
        <div class="auth-aside__message">
          <span class="eyebrow eyebrow--light">A little more organized</span>
          <h1>Good work happens when everyone is on the same page.</h1>
          <p>Keep your team's projects, tasks, and conversations moving forward.</p>
        </div>
        <p class="auth-aside__note">A clear view of what matters, together.</p>
      </aside>
      <section class="auth-main" aria-labelledby="login-title">
        <div class="auth-form-wrap">
          <a class="brand brand--mobile" href="/" data-route>
            <span class="brand-mark" aria-hidden="true">T</span>
            <span>TaskTracker</span>
          </a>
          <div class="auth-heading">
            <span class="eyebrow">Welcome back</span>
            <h2 id="login-title">Sign in to your workspace</h2>
            <p>Pick up where your team left off.</p>
          </div>
          ${appState.authNotice ? `<div class="alert alert--notice" role="status">${escapeHtml(appState.authNotice)}</div>` : ''}
          <div id="form-error" hidden></div>
          <form id="login-form" class="form-stack">
            <label class="field">
              <span>Email</span>
              <input name="email" type="email" autocomplete="email" placeholder="you@example.com" required />
            </label>
            <label class="field">
              <span>Password</span>
              <input name="password" type="password" autocomplete="current-password" placeholder="Enter your password" required />
            </label>
            <button class="button button--primary button--wide" type="submit">Sign in</button>
          </form>
          <p class="auth-switch">New to TaskTracker? <a href="/register" data-route>Create an account</a></p>
          <p class="privacy-note">Your sign-in is protected by a secure, HttpOnly session cookie.</p>
        </div>
      </section>
    </main>
  `

  const form = app.querySelector<HTMLFormElement>('#login-form')
  const error = app.querySelector<HTMLElement>('#form-error')
  form?.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!form.reportValidity() || !error) return
    clearError(error)
    const values = new FormData(form)
    const email = String(values.get('email') ?? '').trim()
    const password = String(values.get('password') ?? '')
    const submitButton = form.querySelector<HTMLButtonElement>('button[type="submit"]')
    if (submitButton) submitButton.disabled = true

    void api.login(email, password)
      .then((user) => {
        appState.currentUser = user
        appState.authNotice = null
        navigate('/teams', true)
      })
      .catch((requestError: unknown) => showError(error, requestError))
      .finally(() => {
        if (submitButton?.isConnected) submitButton.disabled = false
      })
  })
}

export function renderRegistration(): void {
  app.innerHTML = `
    <main class="auth-layout">
      <aside class="auth-aside">
        <a class="brand brand--light" href="/" data-route>
          <span class="brand-mark" aria-hidden="true">T</span>
          <span>TaskTracker</span>
        </a>
        <div class="auth-aside__message">
          <span class="eyebrow eyebrow--light">Start with your team</span>
          <h1>Make space for better teamwork.</h1>
          <p>Bring projects and everyday work into one shared place.</p>
        </div>
        <p class="auth-aside__note">Your next step starts here.</p>
      </aside>
      <section class="auth-main" aria-labelledby="register-title">
        <div class="auth-form-wrap">
          <a class="brand brand--mobile" href="/" data-route>
            <span class="brand-mark" aria-hidden="true">T</span>
            <span>TaskTracker</span>
          </a>
          <div class="auth-heading">
            <span class="eyebrow">Create an account</span>
            <h2 id="register-title">Join TaskTracker</h2>
            <p>Set up your account to start working with your team.</p>
          </div>
          <div id="form-error" hidden></div>
          <form id="register-form" class="form-stack">
            <label class="field">
              <span>Email</span>
              <input name="email" type="email" autocomplete="email" placeholder="you@example.com" required />
            </label>
            <label class="field">
              <span>Username</span>
              <input name="userName" type="text" autocomplete="username" placeholder="How your team will know you" required />
            </label>
            <label class="field">
              <span>Password</span>
              <input name="password" type="password" autocomplete="new-password" placeholder="Create a password" required />
            </label>
            <label class="field">
              <span>Confirm password</span>
              <input name="confirmPassword" type="password" autocomplete="new-password" placeholder="Enter your password again" required />
            </label>
            <button class="button button--primary button--wide" type="submit">Create account</button>
          </form>
          <p class="auth-switch">Already have an account? <a href="/login" data-route>Sign in</a></p>
          <p class="privacy-note">Your password is sent only to the TaskTracker API and is never saved in browser storage.</p>
        </div>
      </section>
    </main>
  `

  const form = app.querySelector<HTMLFormElement>('#register-form')
  const error = app.querySelector<HTMLElement>('#form-error')
  form?.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!form.reportValidity() || !error) return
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

    const submitButton = form.querySelector<HTMLButtonElement>('button[type="submit"]')
    if (submitButton) submitButton.disabled = true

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
        if (submitButton?.isConnected) submitButton.disabled = false
      })
  })
}

function messageFor(error: unknown): string {
  if (error instanceof ApiError) return error.message
  if (error instanceof Error) return error.message
  return 'Please sign in with your new account.'
}
