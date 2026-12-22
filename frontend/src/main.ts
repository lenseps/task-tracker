import './style.css'
import {
  api,
  ApiError,
  type CommentResponse,
  type ProjectResponse,
  type TaskRequest,
  type TaskResponse,
  type TeamListItemResponse,
  type TeamMemberResponse,
  type UserResponse,
} from './api'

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

function formatTimestamp(value: string): string {
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return 'Unavailable'
  return new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' }).format(date)
}

function toDateTimeLocal(value: string | null): string {
  if (!value) return ''
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return ''
  const pad = (part: number): string => String(part).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`
}

function parseDueDate(value: string): string | null {
  if (!value) return null
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? null : date.toISOString()
}

function isTaskStatus(value: string): value is TaskResponse['status'] {
  return value === 'ToDo' || value === 'InProgress' || value === 'InReview' || value === 'Done'
}

function readTaskRequest(values: FormData, errorElement: HTMLElement): TaskRequest | null {
  const title = String(values.get('title') ?? '').trim()
  const description = String(values.get('description') ?? '').trim()
  const status = String(values.get('status') ?? '')
  const dueDateValue = String(values.get('dueDate') ?? '')
  const assigneeIdValue = String(values.get('assigneeId') ?? '')

  if (!title || !description) {
    showError(errorElement, new Error('Task title and description are required.'))
    return null
  }
  if (!isTaskStatus(status)) {
    showError(errorElement, new Error('Choose a valid task status.'))
    return null
  }
  const dueDate = parseDueDate(dueDateValue)
  if (dueDateValue && !dueDate) {
    showError(errorElement, new Error('Enter a valid due date.'))
    return null
  }

  return {
    title,
    description,
    status,
    dueDate,
    assigneeId: assigneeIdValue || null,
  }
}

function formatTaskStatus(status: TaskResponse['status']): string {
  return status.replace(/([a-z])([A-Z])/g, '$1 $2')
}

function memberDisplayName(members: TeamMemberResponse[], userId: string): string {
  const member = members.find((item) => item.userId.toLowerCase() === userId.toLowerCase())
  if (!member) return 'Member information unavailable'
  const name = member.userName?.trim() || member.email || 'Team member'
  return member.userId.toLowerCase() === currentUser?.id.toLowerCase() ? `${name} (you)` : name
}

function renderAssigneeOptions(
  members: TeamMemberResponse[],
  selectedId: string | null,
): string {
  const hasSelectedMember = selectedId !== null &&
    members.some((member) => member.userId.toLowerCase() === selectedId.toLowerCase())
  const options = [
    `<option value=""${selectedId === null ? ' selected' : ''}>Unassigned</option>`,
    ...members.map((member) => {
      const name = member.userName?.trim() || member.email || 'Team member'
      const email = member.userName && member.email ? ` (${member.email})` : ''
      const selected = member.userId.toLowerCase() === selectedId?.toLowerCase()
        ? ' selected'
        : ''
      return `<option value="${escapeHtml(member.userId)}"${selected}>${escapeHtml(`${name}${email}`)}</option>`
    }),
  ]

  if (selectedId !== null && !hasSelectedMember) {
    options.push(`<option value="${escapeHtml(selectedId)}" selected>Unavailable team member</option>`)
  }
  return options.join('')
}

function renderTeamCards(teams: TeamListItemResponse[]): string {
  return teams.map((team) => `
    <a class="team-card" href="/teams/${encodeURIComponent(team.id)}" data-route>
      <div class="team-card__top">
        <span class="team-icon" aria-hidden="true">${escapeHtml(initials(team.name))}</span>
        <span class="role-badge role-badge--${team.role === 'Owner' ? 'owner' : 'member'}">
          ${escapeHtml(team.role)}
        </span>
      </div>
      <h3>${escapeHtml(team.name)}</h3>
      <p class="team-card__description">${escapeHtml(team.description)}</p>
      <div class="team-card__footer">
        <span>View team&nbsp; →</span>
        <span>${escapeHtml(formatDate(team.createdAt))}</span>
      </div>
    </a>
  `).join('')
}

function renderProjectCards(teamId: string, projects: ProjectResponse[]): string {
  return projects.map((project) => `
    <a class="team-card project-card" href="/teams/${encodeURIComponent(teamId)}/projects/${encodeURIComponent(project.id)}" data-route>
      <div class="team-card__top">
        <span class="team-icon" aria-hidden="true">${escapeHtml(initials(project.name))}</span>
        <span class="project-card__arrow" aria-hidden="true">↗</span>
      </div>
      <h3>${escapeHtml(project.name)}</h3>
      <p class="team-card__description">${escapeHtml(project.description || 'No description provided.')}</p>
      <div class="team-card__footer">
        <span>Open project&nbsp; →</span>
        <span>${escapeHtml(formatDate(project.createdAt))}</span>
      </div>
    </a>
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

async function loadTeamProjects(teamId: string, version: number): Promise<void> {
  const state = app.querySelector<HTMLElement>('#projects-state')
  const grid = app.querySelector<HTMLElement>('#project-grid')
  const projectsError = app.querySelector<HTMLElement>('#projects-error')
  if (!state || !grid || !projectsError) return

  state.hidden = false
  state.innerHTML = '<span class="loading-dot"></span> Loading projects…'
  grid.hidden = true
  clearError(projectsError)

  try {
    const response = await api.getTeamProjects(teamId)
    if (version !== renderVersion || !state.isConnected || !grid.isConnected) return
    if (response.projects.length === 0) {
      state.innerHTML = '<div class="empty-state"><h3>This team doesn’t have any projects yet.</h3><p>Create a project to get started.</p></div>'
      return
    }

    state.hidden = true
    grid.innerHTML = renderProjectCards(teamId, response.projects)
    grid.hidden = false
  } catch (error) {
    if (version !== renderVersion) return
    if (redirectForExpiredSession(error)) return
    state.hidden = true
    showError(projectsError, error)
  }
}

function renderTeamDetails(teamId: string, version: number): void {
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
        <a class="back-link" href="/teams" data-route><span aria-hidden="true">←</span> Back to teams</a>
        <div id="team-page-error" hidden></div>
        <div id="team-details-state" class="team-page-state" role="status" aria-live="polite">
          <span class="loading-dot"></span> Loading team details…
        </div>
        <section id="team-details-content" class="team-details-header" hidden aria-labelledby="team-name">
          <div>
            <span class="eyebrow">Team workspace</span>
            <h1 id="team-name"></h1>
            <p id="team-description"></p>
          </div>
          <div class="team-role-card">
            <span class="team-role-card__label">Your role</span>
            <span id="current-team-role"></span>
          </div>
        </section>
        <section id="team-projects-section" class="team-projects-section" hidden aria-labelledby="projects-title">
          <div class="section-heading">
            <div>
              <h2 id="projects-title">Projects</h2>
              <p>Projects in this team workspace.</p>
            </div>
            <button class="button button--primary" id="toggle-project-form" type="button" hidden aria-expanded="false">
              <span aria-hidden="true">＋</span> New project
            </button>
          </div>
          <div id="projects-error" hidden></div>
          <section class="create-project-panel" id="create-project-panel" hidden aria-labelledby="create-project-title">
            <div class="panel-heading">
              <div>
                <span class="eyebrow">Owner controls</span>
                <h2 id="create-project-title">Create a project</h2>
              </div>
              <button class="icon-button" id="close-project-form" type="button" aria-label="Close project form">×</button>
            </div>
            <div id="create-project-error" hidden></div>
            <form id="create-project-form" class="team-form">
              <label class="field">
                <span>Project name</span>
                <input name="name" type="text" maxlength="100" required />
              </label>
              <label class="field">
                <span>Description</span>
                <textarea name="description" rows="3" maxlength="2000" required></textarea>
              </label>
              <div class="form-actions">
                <button class="button button--quiet" id="cancel-project-form" type="button">Cancel</button>
                <button class="button button--primary" type="submit">Create project</button>
              </div>
            </form>
          </section>
          <div id="projects-state" class="team-state" role="status" aria-live="polite">
            <span class="loading-dot"></span> Loading projects…
          </div>
          <div id="project-grid" class="team-grid project-grid" hidden></div>
        </section>
        <section id="team-members-section" class="team-members-section" hidden aria-labelledby="members-title">
          <div class="section-heading">
            <div>
              <h2 id="members-title">Team members</h2>
              <p id="member-count"></p>
            </div>
          </div>
          <div id="members-error" hidden></div>
          <section class="add-member-panel" id="add-member-panel" hidden aria-labelledby="add-member-title">
            <div class="panel-heading">
              <div>
                <span class="eyebrow">Owner controls</span>
                <h2 id="add-member-title">Add a member</h2>
              </div>
            </div>
            <p class="panel-description">The person must already have a TaskTracker account. They’ll be added with the Member role.</p>
            <div id="add-member-error" hidden></div>
            <form id="add-member-form" class="add-member-form">
              <label class="field">
                <span>Account email</span>
                <input name="email" type="email" autocomplete="email" placeholder="person@example.com" required />
              </label>
              <button class="button button--primary" type="submit">Add member</button>
            </form>
          </section>
          <div id="team-members-list" class="member-list" aria-live="polite"></div>
        </section>
      </main>
    </div>
  `

  app.querySelector<HTMLButtonElement>('#logout-button')?.addEventListener('click', (event) => {
    const button = event.currentTarget
    const pageError = app.querySelector<HTMLElement>('#team-page-error')
    if (!(button instanceof HTMLButtonElement) || !pageError) return
    button.disabled = true
    clearError(pageError)
    void api.logout()
      .then(() => {
        currentUser = null
        authNotice = null
        navigate('/login', true)
      })
      .catch((error: unknown) => {
        if (!redirectForExpiredSession(error)) showError(pageError, error)
      })
      .finally(() => {
        if (button.isConnected) button.disabled = false
      })
  })

  const addMemberForm = app.querySelector<HTMLFormElement>('#add-member-form')
  const addMemberError = app.querySelector<HTMLElement>('#add-member-error')
  addMemberForm?.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!addMemberForm.reportValidity() || !addMemberError) return
    clearError(addMemberError)
    const values = new FormData(addMemberForm)
    const memberEmail = String(values.get('email') ?? '').trim()
    const submitButton = addMemberForm.querySelector<HTMLButtonElement>('button[type="submit"]')
    if (submitButton) submitButton.disabled = true

    void api.addTeamMember(teamId, memberEmail)
      .then(async () => {
        if (version !== renderVersion) return
        addMemberForm.reset()
        await refreshTeamMembers(teamId, version)
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === renderVersion && addMemberError.isConnected) showError(addMemberError, error)
      })
      .finally(() => {
        if (submitButton?.isConnected) submitButton.disabled = false
      })
  })

  const projectPanel = app.querySelector<HTMLElement>('#create-project-panel')
  const projectToggle = app.querySelector<HTMLButtonElement>('#toggle-project-form')
  const createProjectForm = app.querySelector<HTMLFormElement>('#create-project-form')
  const createProjectError = app.querySelector<HTMLElement>('#create-project-error')
  const projectsError = app.querySelector<HTMLElement>('#projects-error')
  const setProjectFormVisible = (visible: boolean): void => {
    if (!projectPanel || !projectToggle) return
    projectPanel.hidden = !visible
    projectToggle.setAttribute('aria-expanded', String(visible))
    if (visible) projectPanel.querySelector<HTMLInputElement>('input[name="name"]')?.focus()
  }

  projectToggle?.addEventListener('click', () => {
    setProjectFormVisible(Boolean(projectPanel?.hidden))
    if (createProjectError) clearError(createProjectError)
  })
  app.querySelector<HTMLButtonElement>('#close-project-form')?.addEventListener('click', () => {
    setProjectFormVisible(false)
  })
  app.querySelector<HTMLButtonElement>('#cancel-project-form')?.addEventListener('click', () => {
    createProjectForm?.reset()
    if (createProjectError) clearError(createProjectError)
    setProjectFormVisible(false)
  })
  createProjectForm?.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!createProjectForm.reportValidity() || !createProjectError || !projectsError) return
    clearError(createProjectError)
    clearError(projectsError)
    const values = new FormData(createProjectForm)
    const name = String(values.get('name') ?? '').trim()
    const description = String(values.get('description') ?? '').trim()
    if (!name || !description) {
      showError(createProjectError, new Error('Project name and description are required.'))
      return
    }

    const submitButton = createProjectForm.querySelector<HTMLButtonElement>('button[type="submit"]')
    if (submitButton) submitButton.disabled = true
    void api.createProject(teamId, name, description)
      .then(async () => {
        if (version !== renderVersion) return
        createProjectForm.reset()
        setProjectFormVisible(false)
        await loadTeamProjects(teamId, version)
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === renderVersion && createProjectError.isConnected) showError(createProjectError, error)
      })
      .finally(() => {
        if (submitButton?.isConnected) submitButton.disabled = false
      })
  })

  const membersList = app.querySelector<HTMLElement>('#team-members-list')
  membersList?.addEventListener('click', (event) => {
    if (!(event.target instanceof Element)) return
    const button = event.target.closest<HTMLButtonElement>('[data-remove-member]')
    const userId = button?.dataset.removeMember
    if (!button || !userId) return
    const member = displayedMembers.find((item) => item.userId === userId)
    if (!member || member.userId.toLowerCase() === currentUser?.id.toLowerCase()) return
    const memberName = member.userName || member.email || 'this member'
    if (!window.confirm(`Remove ${memberName} from this team?`)) return

    button.disabled = true
    const membersError = app.querySelector<HTMLElement>('#members-error')
    if (membersError) clearError(membersError)
    void api.removeTeamMember(teamId, userId)
      .then(() => refreshTeamMembers(teamId, version))
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === renderVersion && membersError?.isConnected) showError(membersError, error)
      })
      .finally(() => {
        if (button.isConnected) button.disabled = false
      })
  })

  let displayedMembers: TeamMemberResponse[] = []
  void loadTeamDetails(teamId, version)
  void loadTeamProjects(teamId, version)

  async function refreshTeamMembers(teamId: string, version: number): Promise<void> {
    try {
      const response = await api.getTeamMembers(teamId)
      if (version !== renderVersion) return
      displayedMembers = response.members
      updateTeamMembers(displayedMembers)
    } catch (error) {
      if (version !== renderVersion) return
      if (redirectForExpiredSession(error)) return
      const membersError = app.querySelector<HTMLElement>('#members-error')
      if (membersError) showError(membersError, error)
    }
  }

  async function loadTeamDetails(teamId: string, version: number): Promise<void> {
    const detailsState = app.querySelector<HTMLElement>('#team-details-state')
    const pageError = app.querySelector<HTMLElement>('#team-page-error')
    if (!detailsState || !pageError) return

    try {
      const [team, memberResponse] = await Promise.all([
        api.getTeam(teamId),
        api.getTeamMembers(teamId),
      ])
      if (version !== renderVersion || !detailsState.isConnected) return

      const name = app.querySelector<HTMLElement>('#team-name')
      const description = app.querySelector<HTMLElement>('#team-description')
      const details = app.querySelector<HTMLElement>('#team-details-content')
      const projectsSection = app.querySelector<HTMLElement>('#team-projects-section')
      const membersSection = app.querySelector<HTMLElement>('#team-members-section')
      if (!name || !description || !details || !projectsSection || !membersSection) return

      name.textContent = team.name
      description.textContent = team.description || 'No description provided.'
      details.hidden = false
      detailsState.hidden = true
      projectsSection.hidden = false
      membersSection.hidden = false
      displayedMembers = memberResponse.members
      updateTeamMembers(displayedMembers)
    } catch (error) {
      if (version !== renderVersion) return
      if (redirectForExpiredSession(error)) return
      detailsState.hidden = true
      showError(pageError, error)
    }
  }

  function updateTeamMembers(members: TeamMemberResponse[]): void {
    const member = members.find((item) => item.userId.toLowerCase() === currentUser?.id.toLowerCase())
    if (!member) {
      const pageError = app.querySelector<HTMLElement>('#team-page-error')
      if (pageError) showError(pageError, new ApiError(403, 'Your team membership could not be confirmed.'))
      return
    }

    const role = app.querySelector<HTMLElement>('#current-team-role')
    const list = app.querySelector<HTMLElement>('#team-members-list')
    const count = app.querySelector<HTMLElement>('#member-count')
    const addMemberPanel = app.querySelector<HTMLElement>('#add-member-panel')
    const createProjectButton = app.querySelector<HTMLButtonElement>('#toggle-project-form')
    const createProjectPanel = app.querySelector<HTMLElement>('#create-project-panel')
    if (!role || !list || !count || !addMemberPanel || !createProjectButton || !createProjectPanel) return

    role.innerHTML = `<span class="role-badge role-badge--${member.role === 'Owner' ? 'owner' : 'member'}">${escapeHtml(member.role)}</span>`
    count.textContent = `${members.length} ${members.length === 1 ? 'person' : 'people'} in this team`
    addMemberPanel.hidden = member.role !== 'Owner'
    createProjectButton.hidden = member.role !== 'Owner'
    if (member.role !== 'Owner') createProjectPanel.hidden = true
    list.innerHTML = renderMemberList(members, member.role === 'Owner')
    const membersError = app.querySelector<HTMLElement>('#members-error')
    if (membersError) clearError(membersError)
  }
}

function renderMemberList(members: TeamMemberResponse[], canManage: boolean): string {
  if (members.length === 0) {
    return '<div class="empty-state"><h3>No team members were found.</h3></div>'
  }

  const ownerCount = members.filter((member) => member.role === 'Owner').length
  return members.map((member) => {
    const isCurrentUser = member.userId.toLowerCase() === currentUser?.id.toLowerCase()
    const canRemove = canManage && !isCurrentUser &&
      (member.role !== 'Owner' || ownerCount > 1)
    const userName = member.userName || 'Username unavailable'
    const memberEmail = member.email || 'Email unavailable'
    const joinedAt = formatDate(member.joinedAt) || 'Date unavailable'

    return `
      <article class="member-row">
        <div class="member-identity">
          <strong>${escapeHtml(userName)}${isCurrentUser ? ' <span class="you-label">(you)</span>' : ''}</strong>
          <span>${escapeHtml(memberEmail)}</span>
        </div>
        <div class="member-role">
          <span class="member-field-label">Role</span>
          <span class="role-badge role-badge--${member.role === 'Owner' ? 'owner' : 'member'}">${escapeHtml(member.role)}</span>
        </div>
        <div class="member-joined">
          <span class="member-field-label">Joined</span>
          <span>${escapeHtml(joinedAt)}</span>
        </div>
        <div class="member-actions">
          ${canRemove
            ? `<button class="button button--quiet button--small" type="button" data-remove-member="${escapeHtml(member.userId)}">Remove</button>`
            : ''}
        </div>
      </article>
    `
  }).join('')
}

function renderTaskList(
  tasks: TaskResponse[],
  teamId: string,
  projectId: string,
  members: TeamMemberResponse[],
): string {
  if (tasks.length === 0) {
    return '<div class="empty-state"><h3>This project doesn’t have any tasks yet.</h3></div>'
  }

  return tasks.map((task) => `
    <a class="task-row task-card" href="/teams/${encodeURIComponent(teamId)}/projects/${encodeURIComponent(projectId)}/tasks/${encodeURIComponent(task.id)}" data-route>
      <div class="task-summary">
        <h3>${escapeHtml(task.title)}</h3>
        ${task.description ? `<p>${escapeHtml(task.description)}</p>` : ''}
      </div>
      <div class="task-status">
        <span class="task-field-label">Status</span>
        <span class="task-status-badge task-status-badge--${task.status.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase()}">
          ${escapeHtml(formatTaskStatus(task.status))}
        </span>
      </div>
      <div class="task-meta">
        <span class="task-field-label">Assignee</span>
        <span>${escapeHtml(task.assigneeId ? memberDisplayName(members, task.assigneeId) : 'Unassigned')}</span>
      </div>
      <div class="task-meta">
        <span class="task-field-label">Due date</span>
        <span>${escapeHtml(task.dueDate ? formatDate(task.dueDate) || 'Date unavailable' : 'No due date')}</span>
      </div>
      <span class="task-open-hint">Open task&nbsp; →</span>
    </a>
  `).join('')
}

function renderCommentList(
  comments: CommentResponse[],
  members: TeamMemberResponse[],
): string {
  return comments.map((comment) => {
    const author = memberDisplayName(members, comment.authorId)
    return `
      <li class="comment-card">
        <article>
          <header class="comment-card__header">
            <div>
              <strong class="comment-card__author">${escapeHtml(author)}</strong>
              <time datetime="${escapeHtml(comment.createdAt)}">${escapeHtml(formatTimestamp(comment.createdAt))}</time>
            </div>
            <button
              class="button button--quiet button--small comment-card__delete"
              type="button"
              data-comment-id="${escapeHtml(comment.id)}"
              aria-label="Delete comment by ${escapeHtml(author)}"
            >Delete</button>
          </header>
          <p class="comment-card__content">${escapeHtml(comment.content)}</p>
        </article>
      </li>
    `
  }).join('')
}

function renderProjectDetails(teamId: string, projectId: string, version: number): void {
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
        <a class="back-link" id="project-team-link" href="/teams/${encodeURIComponent(teamId)}" data-route>
          <span aria-hidden="true">←</span> Back to team
        </a>
        <div id="project-page-error" hidden></div>
        <div id="project-loading" class="team-page-state" role="status" aria-live="polite">
          <span class="loading-dot"></span> Loading project…
        </div>
        <div id="project-content" hidden>
          <header class="project-details-header">
            <div>
              <span class="eyebrow" id="project-team-name"></span>
              <h1 id="project-name"></h1>
              <p id="project-description"></p>
            </div>
            <div class="project-owner-controls" id="project-owner-controls" hidden>
              <span class="role-badge role-badge--owner">Owner</span>
              <button class="button button--quiet" id="edit-project-toggle" type="button" aria-expanded="false">
                Edit project
              </button>
              <button class="button button--danger" id="delete-project-button" type="button">Delete project</button>
            </div>
          </header>
          <div id="project-feedback" hidden></div>
          <section class="edit-project-panel" id="edit-project-panel" hidden aria-labelledby="edit-project-title">
            <div class="panel-heading">
              <div>
                <span class="eyebrow">Owner controls</span>
                <h2 id="edit-project-title">Edit project</h2>
              </div>
              <button class="icon-button" id="close-edit-project" type="button" aria-label="Close project editor">×</button>
            </div>
            <form id="edit-project-form" class="team-form">
              <label class="field">
                <span>Project name</span>
                <input name="name" type="text" maxlength="100" required />
              </label>
              <label class="field">
                <span>Description</span>
                <textarea name="description" rows="3" maxlength="2000" required></textarea>
              </label>
              <div class="form-actions">
                <button class="button button--quiet" id="cancel-edit-project" type="button">Cancel</button>
                <button class="button button--primary" type="submit">Save changes</button>
              </div>
            </form>
          </section>
          <section class="project-tasks-section" aria-labelledby="project-tasks-title">
            <div class="section-heading">
              <div>
                <h2 id="project-tasks-title">Tasks</h2>
                <p>Tasks currently in this project.</p>
              </div>
              <button class="button button--primary" id="toggle-create-task" type="button" aria-expanded="false">
                <span aria-hidden="true">＋</span> New task
              </button>
            </div>
            <section class="task-create-panel" id="task-create-panel" hidden aria-labelledby="create-task-title">
              <div class="panel-heading">
                <div>
                  <span class="eyebrow">Team task</span>
                  <h2 id="create-task-title">Create a task</h2>
                </div>
                <button class="icon-button" id="close-create-task" type="button" aria-label="Close task form">×</button>
              </div>
              <div id="create-task-error" hidden></div>
              <form id="create-task-form" class="task-form">
                <label class="field">
                  <span>Title</span>
                  <input name="title" type="text" maxlength="200" required />
                </label>
                <label class="field">
                  <span>Description</span>
                  <textarea name="description" rows="3" maxlength="5000" required></textarea>
                </label>
                <div class="task-form__options">
                  <label class="field">
                    <span>Status</span>
                    <select name="status" required>
                      <option value="ToDo">To do</option>
                      <option value="InProgress">In progress</option>
                      <option value="InReview">In review</option>
                      <option value="Done">Done</option>
                    </select>
                  </label>
                  <label class="field">
                    <span>Due date</span>
                    <input name="dueDate" type="datetime-local" />
                  </label>
                  <label class="field">
                    <span>Assignee</span>
                    <select name="assigneeId">
                      <option value="">Unassigned</option>
                    </select>
                  </label>
                </div>
                <div class="form-actions">
                  <button class="button button--quiet" id="cancel-create-task" type="button">Cancel</button>
                  <button class="button button--primary" type="submit">Create task</button>
                </div>
              </form>
            </section>
            <div id="project-tasks-error" hidden></div>
            <div id="project-tasks-state" class="team-state" role="status" aria-live="polite">
              <span class="loading-dot"></span> Loading tasks…
            </div>
            <div id="project-task-list" class="task-list" hidden></div>
          </section>
        </div>
      </main>
    </div>
  `

  app.querySelector<HTMLButtonElement>('#logout-button')?.addEventListener('click', (event) => {
    const button = event.currentTarget
    const pageError = app.querySelector<HTMLElement>('#project-page-error')
    if (!(button instanceof HTMLButtonElement) || !pageError) return
    button.disabled = true
    clearError(pageError)
    void api.logout()
      .then(() => {
        currentUser = null
        authNotice = null
        navigate('/login', true)
      })
      .catch((error: unknown) => {
        if (!redirectForExpiredSession(error)) showError(pageError, error)
      })
      .finally(() => {
        if (button.isConnected) button.disabled = false
      })
  })

  let project: ProjectResponse | null = null
  let teamMembers: TeamMemberResponse[] = []
  const editPanel = app.querySelector<HTMLElement>('#edit-project-panel')
  const editToggle = app.querySelector<HTMLButtonElement>('#edit-project-toggle')
  const editForm = app.querySelector<HTMLFormElement>('#edit-project-form')
  const feedback = app.querySelector<HTMLElement>('#project-feedback')
  const taskCreatePanel = app.querySelector<HTMLElement>('#task-create-panel')
  const taskCreateToggle = app.querySelector<HTMLButtonElement>('#toggle-create-task')
  const taskCreateForm = app.querySelector<HTMLFormElement>('#create-task-form')
  const taskCreateError = app.querySelector<HTMLElement>('#create-task-error')
  const setTaskCreateFormVisible = (visible: boolean): void => {
    if (!taskCreatePanel || !taskCreateToggle) return
    taskCreatePanel.hidden = !visible
    taskCreateToggle.setAttribute('aria-expanded', String(visible))
    if (visible) taskCreatePanel.querySelector<HTMLInputElement>('input[name="title"]')?.focus()
  }

  taskCreateToggle?.addEventListener('click', () => {
    setTaskCreateFormVisible(Boolean(taskCreatePanel?.hidden))
    if (taskCreateError) clearError(taskCreateError)
  })
  app.querySelector<HTMLButtonElement>('#close-create-task')?.addEventListener('click', () => {
    setTaskCreateFormVisible(false)
  })
  app.querySelector<HTMLButtonElement>('#cancel-create-task')?.addEventListener('click', () => {
    taskCreateForm?.reset()
    if (taskCreateError) clearError(taskCreateError)
    setTaskCreateFormVisible(false)
  })
  taskCreateForm?.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!project || !taskCreateForm.reportValidity() || !taskCreateError) return
    clearError(taskCreateError)
    const request = readTaskRequest(new FormData(taskCreateForm), taskCreateError)
    if (!request) return
    const submitButton = taskCreateForm.querySelector<HTMLButtonElement>('button[type="submit"]')
    if (submitButton) submitButton.disabled = true
    void api.createTask(projectId, request)
      .then(async () => {
        if (version !== renderVersion) return
        taskCreateForm.reset()
        setTaskCreateFormVisible(false)
        await loadProjectTasks()
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === renderVersion && taskCreateError.isConnected) showError(taskCreateError, error)
      })
      .finally(() => {
        if (submitButton?.isConnected) submitButton.disabled = false
      })
  })

  const setEditFormVisible = (visible: boolean): void => {
    if (!editPanel || !editToggle) return
    editPanel.hidden = !visible
    editToggle.setAttribute('aria-expanded', String(visible))
    if (visible) editPanel.querySelector<HTMLInputElement>('input[name="name"]')?.focus()
    if (!visible && feedback) clearError(feedback)
  }

  editToggle?.addEventListener('click', () => {
    if (project && editForm) {
      editForm.reset()
      const nameInput = editForm.querySelector<HTMLInputElement>('input[name="name"]')
      const descriptionInput = editForm.querySelector<HTMLTextAreaElement>('textarea[name="description"]')
      if (nameInput) nameInput.value = project.name
      if (descriptionInput) descriptionInput.value = project.description
    }
    setEditFormVisible(Boolean(editPanel?.hidden))
  })
  app.querySelector<HTMLButtonElement>('#close-edit-project')?.addEventListener('click', () => {
    setEditFormVisible(false)
  })
  app.querySelector<HTMLButtonElement>('#cancel-edit-project')?.addEventListener('click', () => {
    setEditFormVisible(false)
  })

  editForm?.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!project || !editForm.reportValidity() || !feedback) return
    clearError(feedback)
    const values = new FormData(editForm)
    const name = String(values.get('name') ?? '').trim()
    const description = String(values.get('description') ?? '').trim()
    if (!name || !description) {
      showError(feedback, new Error('Project name and description are required.'))
      return
    }

    const submitButton = editForm.querySelector<HTMLButtonElement>('button[type="submit"]')
    if (submitButton) submitButton.disabled = true
    void api.updateProject(projectId, name, description)
      .then((updatedProject) => {
        if (version !== renderVersion) return
        project = updatedProject
        const projectName = app.querySelector<HTMLElement>('#project-name')
        const projectDescription = app.querySelector<HTMLElement>('#project-description')
        if (projectName) projectName.textContent = updatedProject.name
        if (projectDescription) projectDescription.textContent = updatedProject.description
        setEditFormVisible(false)
        if (feedback) {
          feedback.innerHTML = '<div class="alert alert--notice" role="status">Project updated.</div>'
          feedback.hidden = false
        }
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === renderVersion && feedback?.isConnected) showError(feedback, error)
      })
      .finally(() => {
        if (submitButton?.isConnected) submitButton.disabled = false
      })
  })

  app.querySelector<HTMLButtonElement>('#delete-project-button')?.addEventListener('click', (event) => {
    const button = event.currentTarget
    if (!(button instanceof HTMLButtonElement) || !project || !feedback) return
    if (!window.confirm(`Delete "${project.name}" and its tasks, comments, and label assignments? This cannot be undone.`)) {
      return
    }

    button.disabled = true
    clearError(feedback)
    void api.deleteProject(projectId)
      .then(() => {
        if (version === renderVersion) navigate(`/teams/${encodeURIComponent(teamId)}`)
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === renderVersion && feedback.isConnected) showError(feedback, error)
      })
      .finally(() => {
        if (button.isConnected) button.disabled = false
      })
  })

  void loadProject()

  async function loadProject(): Promise<void> {
    const loading = app.querySelector<HTMLElement>('#project-loading')
    const pageError = app.querySelector<HTMLElement>('#project-page-error')
    if (!loading || !pageError) return

    try {
      const [teamsResponse, projectsResponse, membersResponse] = await Promise.all([
        api.getTeams(),
        api.getTeamProjects(teamId),
        api.getTeamMembers(teamId),
      ])
      if (version !== renderVersion || !loading.isConnected) return

      const team = teamsResponse.teams.find((item) => item.id.toLowerCase() === teamId.toLowerCase())
      if (!team) throw new ApiError(404, 'This team is not available to your account.')
      project = projectsResponse.projects.find((item) =>
        item.id.toLowerCase() === projectId.toLowerCase() &&
        item.teamId.toLowerCase() === teamId.toLowerCase(),
      ) ?? null
      if (!project) throw new ApiError(404, 'The project was not found in this team.')
      teamMembers = membersResponse.members

      const projectContent = app.querySelector<HTMLElement>('#project-content')
      const teamName = app.querySelector<HTMLElement>('#project-team-name')
      const projectName = app.querySelector<HTMLElement>('#project-name')
      const projectDescription = app.querySelector<HTMLElement>('#project-description')
      const ownerControls = app.querySelector<HTMLElement>('#project-owner-controls')
      const assigneeSelect = taskCreateForm?.querySelector<HTMLSelectElement>('select[name="assigneeId"]')
      const nameInput = editForm?.querySelector<HTMLInputElement>('input[name="name"]')
      const descriptionInput = editForm?.querySelector<HTMLTextAreaElement>('textarea[name="description"]')
      if (!projectContent || !teamName || !projectName || !projectDescription || !ownerControls) return

      teamName.textContent = team.name
      projectName.textContent = project.name
      projectDescription.textContent = project.description || 'No description provided.'
      ownerControls.hidden = team.role !== 'Owner'
      if (assigneeSelect) assigneeSelect.innerHTML = renderAssigneeOptions(teamMembers, null)
      if (nameInput) nameInput.value = project.name
      if (descriptionInput) descriptionInput.value = project.description
      projectContent.hidden = false
      loading.hidden = true
      void loadProjectTasks()
    } catch (error) {
      if (version !== renderVersion) return
      if (redirectForExpiredSession(error)) return
      loading.hidden = true
      showError(pageError, error)
    }
  }

  async function loadProjectTasks(): Promise<void> {
    const state = app.querySelector<HTMLElement>('#project-tasks-state')
    const taskList = app.querySelector<HTMLElement>('#project-task-list')
    const tasksError = app.querySelector<HTMLElement>('#project-tasks-error')
    if (!state || !taskList || !tasksError) return

    state.hidden = false
    state.innerHTML = '<span class="loading-dot"></span> Loading tasks…'
    taskList.hidden = true
    clearError(tasksError)
    try {
      const response = await api.getProjectTasks(projectId)
      if (version !== renderVersion || !state.isConnected) return
      state.hidden = true
      if (response.tasks.length === 0) {
        state.innerHTML = '<div class="empty-state"><h3>This project doesn’t have any tasks yet.</h3></div>'
        state.hidden = false
        return
      }
      taskList.innerHTML = renderTaskList(response.tasks, teamId, projectId, teamMembers)
      taskList.hidden = false
    } catch (error) {
      if (version !== renderVersion) return
      if (redirectForExpiredSession(error)) return
      state.hidden = true
      showError(tasksError, error)
    }
  }
}

function renderTaskDetails(teamId: string, projectId: string, taskId: string, version: number): void {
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
        <a class="back-link" href="/teams/${encodeURIComponent(teamId)}/projects/${encodeURIComponent(projectId)}" data-route>
          <span aria-hidden="true">←</span> Back to project
        </a>
        <div id="task-page-error" hidden></div>
        <div id="task-loading" class="team-page-state" role="status" aria-live="polite">
          <span class="loading-dot"></span> Loading task…
        </div>
        <article id="task-content" hidden>
          <header class="task-details-header">
            <div>
              <span class="eyebrow" id="task-project-name"></span>
              <h1 id="task-title"></h1>
              <p id="task-description"></p>
            </div>
            <div class="task-actions" id="task-controls" hidden>
              <span id="task-status"></span>
              <button class="button button--quiet" id="edit-task-toggle" type="button" aria-expanded="false">
                Edit task
              </button>
              <button class="button button--danger" id="delete-task-button" type="button">Delete task</button>
            </div>
          </header>
          <div class="task-details-grid">
            <div><dt>Assignee</dt><dd id="task-assignee"></dd></div>
            <div><dt>Author</dt><dd id="task-author"></dd></div>
            <div><dt>Due date</dt><dd id="task-due-date"></dd></div>
            <div><dt>Created</dt><dd id="task-created-at"></dd></div>
            <div><dt>Last updated</dt><dd id="task-updated-at"></dd></div>
          </div>
          <div id="task-feedback" hidden></div>
          <section class="edit-task-panel" id="edit-task-panel" hidden aria-labelledby="edit-task-heading">
            <div class="panel-heading">
              <div>
                <span class="eyebrow">Team task</span>
                <h2 id="edit-task-heading">Edit task</h2>
              </div>
              <button class="icon-button" id="close-edit-task" type="button" aria-label="Close task editor">×</button>
            </div>
            <form id="edit-task-form" class="task-form">
              <label class="field">
                <span>Title</span>
                <input name="title" type="text" maxlength="200" required />
              </label>
              <label class="field">
                <span>Description</span>
                <textarea name="description" rows="3" maxlength="5000" required></textarea>
              </label>
              <div class="task-form__options">
                <label class="field">
                  <span>Status</span>
                  <select name="status" required>
                    <option value="ToDo">To do</option>
                    <option value="InProgress">In progress</option>
                    <option value="InReview">In review</option>
                    <option value="Done">Done</option>
                  </select>
                </label>
                <label class="field">
                  <span>Due date</span>
                  <input name="dueDate" type="datetime-local" />
                </label>
                <label class="field">
                  <span>Assignee</span>
                  <select name="assigneeId"></select>
                </label>
              </div>
              <div class="form-actions">
                <button class="button button--quiet" id="cancel-edit-task" type="button">Cancel</button>
                <button class="button button--primary" type="submit">Save changes</button>
              </div>
            </form>
          </section>
          <section class="comments-section" aria-labelledby="comments-title">
            <div class="section-heading comments-section__heading">
              <div>
                <h2 id="comments-title">Comments</h2>
                <p>Conversation about this task.</p>
              </div>
            </div>
            <div id="comment-feedback" hidden></div>
            <form id="create-comment-form" class="comment-form">
              <label class="field">
                <span>Write a comment</span>
                <textarea
                  name="content"
                  rows="4"
                  maxlength="4000"
                  placeholder="Share an update or ask a question…"
                  required
                ></textarea>
              </label>
              <div class="comment-form__actions">
                <span>Up to 4,000 characters</span>
                <button class="button button--primary" type="submit">Add comment</button>
              </div>
            </form>
            <div id="comments-error" hidden></div>
            <button class="button button--quiet button--small" id="retry-comments" type="button" hidden>
              Retry loading comments
            </button>
            <div id="comments-state" class="team-state" role="status" aria-live="polite">
              <span class="loading-dot"></span> Loading comments…
            </div>
            <ol id="comment-list" class="comment-list" aria-label="Comments on this task" hidden></ol>
          </section>
        </article>
      </main>
    </div>
  `

  app.querySelector<HTMLButtonElement>('#logout-button')?.addEventListener('click', (event) => {
    const button = event.currentTarget
    const pageError = app.querySelector<HTMLElement>('#task-page-error')
    if (!(button instanceof HTMLButtonElement) || !pageError) return
    button.disabled = true
    clearError(pageError)
    void api.logout()
      .then(() => {
        currentUser = null
        authNotice = null
        navigate('/login', true)
      })
      .catch((error: unknown) => {
        if (!redirectForExpiredSession(error)) showError(pageError, error)
      })
      .finally(() => {
        if (button.isConnected) button.disabled = false
      })
  })

  let project: ProjectResponse | null = null
  let task: TaskResponse | null = null
  let teamMembers: TeamMemberResponse[] = []
  const editPanel = app.querySelector<HTMLElement>('#edit-task-panel')
  const editToggle = app.querySelector<HTMLButtonElement>('#edit-task-toggle')
  const editForm = app.querySelector<HTMLFormElement>('#edit-task-form')
  const feedback = app.querySelector<HTMLElement>('#task-feedback')
  const commentForm = app.querySelector<HTMLFormElement>('#create-comment-form')
  const commentFeedback = app.querySelector<HTMLElement>('#comment-feedback')
  const commentList = app.querySelector<HTMLOListElement>('#comment-list')
  const commentsState = app.querySelector<HTMLElement>('#comments-state')
  const commentsError = app.querySelector<HTMLElement>('#comments-error')
  const retryCommentsButton = app.querySelector<HTMLButtonElement>('#retry-comments')
  let commentSubmitting = false

  commentForm?.addEventListener('submit', (event) => {
    event.preventDefault()
    if (commentSubmitting || !commentForm.reportValidity() || !commentFeedback) return
    clearError(commentFeedback)
    const content = String(new FormData(commentForm).get('content') ?? '').trim()
    if (!content) {
      showError(commentFeedback, new Error('Comment content is required.'))
      return
    }
    if (content.length > 4000) {
      showError(commentFeedback, new Error('Comments must be 4,000 characters or fewer.'))
      return
    }

    const submitButton = commentForm.querySelector<HTMLButtonElement>('button[type="submit"]')
    const contentInput = commentForm.querySelector<HTMLTextAreaElement>('textarea[name="content"]')
    commentSubmitting = true
    commentForm.setAttribute('aria-busy', 'true')
    if (submitButton) submitButton.disabled = true
    if (contentInput) contentInput.disabled = true

    void api.createComment(taskId, content)
      .then(async () => {
        if (version !== renderVersion) return
        commentForm.reset()
        await loadComments()
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === renderVersion && commentFeedback.isConnected) showError(commentFeedback, error)
      })
      .finally(() => {
        commentSubmitting = false
        if (commentForm.isConnected) commentForm.removeAttribute('aria-busy')
        if (submitButton?.isConnected) submitButton.disabled = false
        if (contentInput?.isConnected) contentInput.disabled = false
      })
  })

  retryCommentsButton?.addEventListener('click', () => {
    void loadComments()
  })

  commentList?.addEventListener('click', (event) => {
    if (!(event.target instanceof Element)) return
    const button = event.target.closest<HTMLButtonElement>('button[data-comment-id]')
    const commentId = button?.dataset.commentId
    if (!button || !commentId || !commentFeedback) return
    if (!window.confirm('Delete this comment? This action cannot be undone.')) return

    button.disabled = true
    clearError(commentFeedback)
    void api.deleteComment(commentId)
      .then(async () => {
        if (version === renderVersion) await loadComments()
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === renderVersion && commentFeedback.isConnected) showError(commentFeedback, error)
      })
      .finally(() => {
        if (button.isConnected) button.disabled = false
      })
  })

  const setEditFormVisible = (visible: boolean): void => {
    if (!editPanel || !editToggle) return
    editPanel.hidden = !visible
    editToggle.setAttribute('aria-expanded', String(visible))
    if (visible) editPanel.querySelector<HTMLInputElement>('input[name="title"]')?.focus()
    if (!visible && feedback) clearError(feedback)
  }

  editToggle?.addEventListener('click', () => {
    if (task) populateTaskForm(task)
    setEditFormVisible(Boolean(editPanel?.hidden))
  })
  app.querySelector<HTMLButtonElement>('#close-edit-task')?.addEventListener('click', () => {
    setEditFormVisible(false)
  })
  app.querySelector<HTMLButtonElement>('#cancel-edit-task')?.addEventListener('click', () => {
    setEditFormVisible(false)
  })

  editForm?.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!task || !editForm.reportValidity() || !feedback) return
    clearError(feedback)
    const values = new FormData(editForm)
    const request = readTaskRequest(values, feedback)
    if (!request) return

    const submitButton = editForm.querySelector<HTMLButtonElement>('button[type="submit"]')
    if (submitButton) submitButton.disabled = true
    void api.updateTask(taskId, request)
      .then(async (updatedTask) => {
        if (version !== renderVersion) return
        task = updatedTask
        updateTaskView(updatedTask)
        setEditFormVisible(false)
        await refreshTaskDetails()
        if (feedback) {
          feedback.innerHTML = '<div class="alert alert--notice" role="status">Task updated.</div>'
          feedback.hidden = false
        }
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === renderVersion && feedback?.isConnected) showError(feedback, error)
      })
      .finally(() => {
        if (submitButton?.isConnected) submitButton.disabled = false
      })
  })

  app.querySelector<HTMLButtonElement>('#delete-task-button')?.addEventListener('click', (event) => {
    const button = event.currentTarget
    if (!(button instanceof HTMLButtonElement) || !task) return
    if (!window.confirm(`Delete "${task.title}"? This action cannot be undone.`)) return

    button.disabled = true
    if (feedback) clearError(feedback)
    void api.deleteTask(taskId)
      .then(() => {
        if (version === renderVersion) {
          navigate(`/teams/${encodeURIComponent(teamId)}/projects/${encodeURIComponent(projectId)}`)
        }
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === renderVersion && feedback?.isConnected) showError(feedback, error)
      })
      .finally(() => {
        if (button.isConnected) button.disabled = false
      })
  })

  void loadTask()

  async function loadComments(): Promise<void> {
    if (!commentsState || !commentList || !commentsError || !retryCommentsButton) return

    commentsState.hidden = false
    commentsState.innerHTML = '<span class="loading-dot"></span> Loading comments…'
    commentList.hidden = true
    commentList.replaceChildren()
    clearError(commentsError)
    retryCommentsButton.hidden = true
    try {
      const response = await api.getTaskComments(taskId)
      if (version !== renderVersion || !commentsState.isConnected) return
      if (response.comments.length === 0) {
        commentsState.innerHTML = '<div class="empty-state"><h3>No comments yet.</h3><p>Start the conversation with your team.</p></div>'
        return
      }

      commentsState.hidden = true
      commentList.innerHTML = renderCommentList(response.comments, teamMembers)
      commentList.hidden = false
    } catch (error) {
      if (version !== renderVersion) return
      if (redirectForExpiredSession(error)) return
      commentsState.hidden = true
      showError(commentsError, error)
      retryCommentsButton.hidden = false
    }
  }

  function populateTaskForm(value: TaskResponse): void {
    const title = editForm?.querySelector<HTMLInputElement>('input[name="title"]')
    const description = editForm?.querySelector<HTMLTextAreaElement>('textarea[name="description"]')
    const status = editForm?.querySelector<HTMLSelectElement>('select[name="status"]')
    const dueDate = editForm?.querySelector<HTMLInputElement>('input[name="dueDate"]')
    const assignee = editForm?.querySelector<HTMLSelectElement>('select[name="assigneeId"]')
    if (title) title.value = value.title
    if (description) description.value = value.description
    if (status) status.value = value.status
    if (dueDate) dueDate.value = toDateTimeLocal(value.dueDate)
    if (assignee) assignee.innerHTML = renderAssigneeOptions(teamMembers, value.assigneeId)
  }

  function updateTaskView(value: TaskResponse): void {
    const title = app.querySelector<HTMLElement>('#task-title')
    const description = app.querySelector<HTMLElement>('#task-description')
    const status = app.querySelector<HTMLElement>('#task-status')
    const assignee = app.querySelector<HTMLElement>('#task-assignee')
    const author = app.querySelector<HTMLElement>('#task-author')
    const dueDate = app.querySelector<HTMLElement>('#task-due-date')
    const createdAt = app.querySelector<HTMLElement>('#task-created-at')
    const updatedAt = app.querySelector<HTMLElement>('#task-updated-at')
    if (!title || !description || !status || !assignee || !author || !dueDate || !createdAt || !updatedAt) return

    title.textContent = value.title
    description.textContent = value.description || 'No description provided.'
    status.innerHTML = `<span class="task-status-badge task-status-badge--${value.status.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase()}">${escapeHtml(formatTaskStatus(value.status))}</span>`
    assignee.textContent = value.assigneeId
      ? memberDisplayName(teamMembers, value.assigneeId)
      : 'Unassigned'
    author.textContent = memberDisplayName(teamMembers, value.createdById)
    dueDate.textContent = value.dueDate ? formatDate(value.dueDate) || 'Date unavailable' : 'No due date'
    createdAt.textContent = formatTimestamp(value.createdAt)
    updatedAt.textContent = formatTimestamp(value.updatedAt)
    populateTaskForm(value)
  }

  async function loadTask(): Promise<void> {
    const loading = app.querySelector<HTMLElement>('#task-loading')
    const pageError = app.querySelector<HTMLElement>('#task-page-error')
    if (!loading || !pageError) return

    try {
      const projectsResponse = await api.getTeamProjects(teamId)
      if (version !== renderVersion || !loading.isConnected) return
      project = projectsResponse.projects.find((item) =>
        item.id.toLowerCase() === projectId.toLowerCase() &&
        item.teamId.toLowerCase() === teamId.toLowerCase(),
      ) ?? null
      if (!project) throw new ApiError(404, 'The project was not found in this team.')

      const [tasksResponse, membersResponse] = await Promise.all([
        api.getProjectTasks(projectId),
        api.getTeamMembers(teamId),
      ])
      if (version !== renderVersion || !loading.isConnected) return
      task = tasksResponse.tasks.find((item) => item.id.toLowerCase() === taskId.toLowerCase()) ?? null
      if (!task) throw new ApiError(404, 'The task was not found in this project.')
      teamMembers = membersResponse.members

      const projectName = app.querySelector<HTMLElement>('#task-project-name')
      const projectLink = app.querySelector<HTMLAnchorElement>('.back-link')
      const content = app.querySelector<HTMLElement>('#task-content')
      const controls = app.querySelector<HTMLElement>('#task-controls')
      if (!projectName || !projectLink || !content || !controls) return

      projectName.textContent = project.name
      projectLink.setAttribute('aria-label', `Back to ${project.name}`)
      controls.hidden = false
      updateTaskView(task)
      content.hidden = false
      loading.hidden = true
      void loadComments()
    } catch (error) {
      if (version !== renderVersion) return
      if (redirectForExpiredSession(error)) return
      loading.hidden = true
      showError(pageError, error)
    }
  }

  async function refreshTaskDetails(): Promise<void> {
    const response = await api.getProjectTasks(projectId)
    const updatedTask = response.tasks.find((item) => item.id.toLowerCase() === taskId.toLowerCase())
    if (!updatedTask) throw new ApiError(404, 'The task was not found in this project.')
    task = updatedTask
    updateTaskView(updatedTask)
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
    const teamRoute = /^\/teams\/([^/]+)$/.exec(path)
    if (teamRoute) {
      renderTeamDetails(teamRoute[1], renderVersion)
      return
    }
    const taskRoute = /^\/teams\/([^/]+)\/projects\/([^/]+)\/tasks\/([^/]+)$/.exec(path)
    if (taskRoute) {
      renderTaskDetails(taskRoute[1], taskRoute[2], taskRoute[3], renderVersion)
      return
    }
    const projectRoute = /^\/teams\/([^/]+)\/projects\/([^/]+)$/.exec(path)
    if (projectRoute) {
      renderProjectDetails(projectRoute[1], projectRoute[2], renderVersion)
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
