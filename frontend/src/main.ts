import './style.css'
import { api, ApiError, type TeamListItemResponse, type UserResponse } from './api'

const appElement = document.querySelector<HTMLElement>('#app')
if (!appElement) throw new Error('The application root element is missing.')
const app: HTMLElement = appElement

let currentUser: UserResponse | null = null
let sessionInitialized = false
let sessionError: unknown = null
let authNotice: string | null = null
let renderVersion = 0

function escapeHtml(value: string): string {
  return value.replace(/[&<>"']/g, (character) => {
    const entities: Record<string, string> = {
      '&': '&amp;',
      '<': '&lt;',
      '>': '&gt;',
      '"': '&quot;',
      "'": '&#39;',
    }
    return entities[character] ?? character
  })
}

function errorMarkup(error: unknown): string {
  const apiError = error instanceof ApiError
    ? error
    : new ApiError(0, error instanceof Error ? error.message : 'Something went wrong.')
  const validationMessages = Object.entries(apiError.validationErrors)
    .flatMap(([field, messages]) => messages.map((message) => `${field}: ${message}`))
    .map((message) => `<li>${escapeHtml(message)}</li>`)
    .join('')

  return `
    <div class="alert alert--error" role="alert">
      <p>${escapeHtml(apiError.message)}</p>
      ${validationMessages ? `<ul>${validationMessages}</ul>` : ''}
    </div>
  `
}

function showError(element: HTMLElement, error: unknown): void {
  element.innerHTML = errorMarkup(error)
  element.hidden = false
}

function clearError(element: HTMLElement): void {
  element.replaceChildren()
  element.hidden = true
}

function navigate(path: string, replace = false): void {
  if (replace) {
    window.history.replaceState({}, '', path)
  } else {
    window.history.pushState({}, '', path)
  }
  render()
}

function normalizePath(path: string): string {
  return path.replace(/\/+$/, '') || '/'
}

function renderLoading(): void {
  app.innerHTML = `
    <main class="loading-screen" role="status" aria-live="polite">
      <span class="brand-mark" aria-hidden="true">T</span>
      <p>Checking your session…</p>
    </main>
  `
}

function renderSessionError(): void {
  app.innerHTML = `
    <main class="loading-screen loading-screen--error">
      <span class="brand-mark" aria-hidden="true">T</span>
      <h1>TaskTracker is temporarily unavailable</h1>
      <div id="session-error"></div>
      <button class="button button--primary" id="retry-session" type="button">Try again</button>
    </main>
  `
  const error = app.querySelector<HTMLElement>('#session-error')
  if (error && sessionError) showError(error, sessionError)
  app.querySelector<HTMLButtonElement>('#retry-session')?.addEventListener('click', () => {
    void initializeSession()
  })
}

function renderLogin(): void {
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
          ${authNotice ? `<div class="alert alert--notice" role="status">${escapeHtml(authNotice)}</div>` : ''}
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
        currentUser = user
        authNotice = null
        navigate('/teams', true)
      })
      .catch((requestError: unknown) => showError(error, requestError))
      .finally(() => {
        if (submitButton?.isConnected) submitButton.disabled = false
      })
  })
}

function renderRegistration(): void {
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
          currentUser = await api.login(email, password)
          authNotice = null
          navigate('/teams', true)
        } catch (loginError) {
          currentUser = null
          authNotice = `Your account was created, but automatic sign-in failed. ${messageFor(loginError)}`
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

function initials(value: string): string {
  const parts = value.trim().split(/[\s@._-]+/).filter(Boolean)
  return parts.slice(0, 2).map((part) => part.charAt(0).toUpperCase()).join('') || 'U'
}

function formatDate(value: string): string {
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return ''
  return new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' }).format(date)
}

function renderTeamCards(teams: TeamListItemResponse[]): string {
  return teams.map((team) => `
    <article class="team-card">
      <div class="team-card__top">
        <span class="team-icon" aria-hidden="true">${escapeHtml(initials(team.name))}</span>
        <span class="role-badge role-badge--${team.role === 'Owner' ? 'owner' : 'member'}">
          ${escapeHtml(team.role)}
        </span>
      </div>
      <h3>${escapeHtml(team.name)}</h3>
      <p class="team-card__description">${escapeHtml(team.description)}</p>
      <div class="team-card__footer">
        <span>Team workspace</span>
        <span>${escapeHtml(formatDate(team.createdAt))}</span>
      </div>
    </article>
  `).join('')
}

function showTeamState(message: string, isError = false): void {
  const state = app.querySelector<HTMLElement>('#team-state')
  const grid = app.querySelector<HTMLElement>('#team-grid')
  if (!state || !grid) return
  state.innerHTML = isError
    ? `<div class="alert alert--error" role="alert">${escapeHtml(message)}</div>`
    : `<div class="empty-state"><span class="empty-state__icon" aria-hidden="true">✦</span><h3>${escapeHtml(message)}</h3></div>`
  state.hidden = false
  grid.hidden = true
}

function redirectForExpiredSession(error: unknown): boolean {
  if (!(error instanceof ApiError) || error.status !== 401) return false
  currentUser = null
  authNotice = 'Your session has ended. Sign in to continue.'
  navigate('/login', true)
  return true
}

function renderTeams(version: number): void {
  const userName = currentUser?.userName ?? ''
  const email = currentUser?.email ?? ''
  app.innerHTML = `
    <div class="app-shell">
      <header class="topbar">
        <a class="brand" href="/teams" data-route>
          <span class="brand-mark" aria-hidden="true">T</span>
          <span>TaskTracker</span>
        </a>
        <div class="topbar__account">
          <span class="avatar" aria-hidden="true">${escapeHtml(initials(userName || email))}</span>
          <span class="account-name">${escapeHtml(userName)}</span>
          <button class="button button--quiet button--small" id="logout-button" type="button">Sign out</button>
        </div>
      </header>
      <main class="workspace">
        <section class="workspace-hero">
          <div>
            <span class="eyebrow">Your workspace</span>
            <h1>Your teams</h1>
            <p>Choose a team to get started, or create a new space for your people.</p>
          </div>
          <button class="button button--primary" id="toggle-team-form" type="button" aria-expanded="false">
            <span aria-hidden="true">＋</span> Create a team
          </button>
        </section>
        <div id="team-page-error" hidden></div>
        <section class="create-team-panel" id="create-team-panel" hidden aria-labelledby="create-team-title">
          <div class="panel-heading">
            <div>
              <span class="eyebrow">New workspace</span>
              <h2 id="create-team-title">Create a team</h2>
            </div>
            <button class="icon-button" id="close-team-form" type="button" aria-label="Close team form">×</button>
          </div>
          <div id="team-form-error" hidden></div>
          <form id="create-team-form" class="team-form">
            <label class="field">
              <span>Team name</span>
              <input name="name" type="text" placeholder="e.g. Product team" required />
            </label>
            <label class="field">
              <span>Description</span>
              <textarea name="description" rows="3" placeholder="What will this team work on?" required></textarea>
            </label>
            <div class="form-actions">
              <button class="button button--quiet" id="cancel-team-form" type="button">Cancel</button>
              <button class="button button--primary" type="submit">Create team</button>
            </div>
          </form>
        </section>
        <section class="team-section" aria-labelledby="team-list-title">
          <div class="section-heading">
            <div>
              <h2 id="team-list-title">All teams</h2>
              <p>Teams you belong to are listed here.</p>
            </div>
            <span class="section-label">Private to your membership</span>
          </div>
          <div id="team-state" class="team-state" role="status" aria-live="polite">
            <span class="loading-dot"></span> Loading your teams…
          </div>
          <div class="team-grid" id="team-grid" hidden></div>
        </section>
      </main>
    </div>
  `

  const teamError = app.querySelector<HTMLElement>('#team-page-error')
  const formError = app.querySelector<HTMLElement>('#team-form-error')
  const teamPanel = app.querySelector<HTMLElement>('#create-team-panel')
  const toggleButton = app.querySelector<HTMLButtonElement>('#toggle-team-form')
  const form = app.querySelector<HTMLFormElement>('#create-team-form')

  const setTeamFormVisible = (visible: boolean): void => {
    if (!teamPanel || !toggleButton) return
    teamPanel.hidden = !visible
    toggleButton.setAttribute('aria-expanded', String(visible))
    if (visible) teamPanel.querySelector<HTMLInputElement>('input[name="name"]')?.focus()
  }

  toggleButton?.addEventListener('click', () => {
    setTeamFormVisible(Boolean(teamPanel?.hidden))
    if (formError) clearError(formError)
  })
  app.querySelector<HTMLButtonElement>('#close-team-form')?.addEventListener('click', () => setTeamFormVisible(false))
  app.querySelector<HTMLButtonElement>('#cancel-team-form')?.addEventListener('click', () => {
    form?.reset()
    if (formError) clearError(formError)
    setTeamFormVisible(false)
  })

  form?.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!form.reportValidity() || !formError || !teamError) return
    clearError(formError)
    clearError(teamError)
    const values = new FormData(form)
    const name = String(values.get('name') ?? '').trim()
    const description = String(values.get('description') ?? '').trim()
    if (!name || !description) {
      showError(formError, new Error('Team name and description are required.'))
      return
    }

    const submitButton = form.querySelector<HTMLButtonElement>('button[type="submit"]')
    if (submitButton) submitButton.disabled = true
    void api.createTeam(name, description)
      .then(async () => {
        if (version !== renderVersion) return
        form.reset()
        setTeamFormVisible(false)
        await loadTeams(version)
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (formError.isConnected) showError(formError, error)
      })
      .finally(() => {
        if (submitButton?.isConnected) submitButton.disabled = false
      })
  })

  app.querySelector<HTMLButtonElement>('#logout-button')?.addEventListener('click', (event) => {
    const button = event.currentTarget
    if (!(button instanceof HTMLButtonElement) || !teamError) return
    button.disabled = true
    clearError(teamError)
    void api.logout()
      .then(() => {
        currentUser = null
        authNotice = null
        navigate('/login', true)
      })
      .catch((error: unknown) => {
        if (!redirectForExpiredSession(error)) showError(teamError, error)
      })
      .finally(() => {
        if (button.isConnected) button.disabled = false
      })
  })

  void loadTeams(version)
}

async function loadTeams(version: number): Promise<void> {
  const state = app.querySelector<HTMLElement>('#team-state')
  const grid = app.querySelector<HTMLElement>('#team-grid')
  const pageError = app.querySelector<HTMLElement>('#team-page-error')
  if (!state || !grid || !pageError) return
  state.hidden = false
  state.innerHTML = '<span class="loading-dot"></span> Loading your teams…'
  grid.hidden = true
  clearError(pageError)

  try {
    const response = await api.getTeams()
    if (version !== renderVersion || !state.isConnected || !grid.isConnected) return
    if (response.teams.length === 0) {
      showTeamState('You haven’t joined a team yet. Create one to get started.')
      return
    }

    state.hidden = true
    grid.innerHTML = renderTeamCards(response.teams)
    grid.hidden = false
  } catch (error) {
    if (version !== renderVersion) return
    if (redirectForExpiredSession(error)) return
    state.hidden = true
    showError(pageError, error)
  }
}

function render(): void {
  renderVersion += 1
  const path = normalizePath(window.location.pathname)

  if (!sessionInitialized) {
    renderLoading()
    return
  }

  if (sessionError) {
    renderSessionError()
    return
  }

  if (currentUser) {
    if (path === '/login' || path === '/register' || path === '/') {
      navigate('/teams', true)
      return
    }
    if (path === '/teams') {
      renderTeams(renderVersion)
      return
    }
    navigate('/teams', true)
    return
  }

  if (path === '/register') {
    renderRegistration()
    return
  }
  if (path === '/login') {
    renderLogin()
    return
  }
  navigate('/login', true)
}

async function initializeSession(): Promise<void> {
  sessionInitialized = false
  sessionError = null
  render()

  try {
    currentUser = await api.getCurrentUser()
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) {
      currentUser = null
    } else {
      sessionError = error
    }
  } finally {
    sessionInitialized = true
    render()
  }
}

document.addEventListener('click', (event) => {
  if (!(event.target instanceof Element)) return
  const link = event.target.closest<HTMLAnchorElement>('a[data-route]')
  if (!link || event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) {
    return
  }
  if (link.origin !== window.location.origin) return
  event.preventDefault()
  navigate(link.pathname)
})

window.addEventListener('popstate', render)
void initializeSession()
