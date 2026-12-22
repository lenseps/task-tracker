import { ApiError, api } from '../api/client'
import { app } from './root'
import { configureNavigation, navigate } from './navigation'
import { appState } from './state'
import { showError } from '../utils/dom'
import { renderLogin, renderRegistration } from '../pages/auth'
import { renderTeams } from '../pages/teams'
import { renderTeamDetails } from '../pages/team-details'
import { renderProjectDetails } from '../pages/project'
import { renderTaskDetails } from '../pages/task'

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
  if (error && appState.sessionError) showError(error, appState.sessionError)
  app.querySelector<HTMLButtonElement>('#retry-session')?.addEventListener('click', () => {
    void initializeSession()
  })
}

function normalizePath(path: string): string {
  return path.replace(/\/+$/, '') || '/'
}

function render(): void {
  appState.renderVersion += 1
  const path = normalizePath(window.location.pathname)

  if (!appState.sessionInitialized) {
    renderLoading()
    return
  }

  if (appState.sessionError) {
    renderSessionError()
    return
  }

  if (appState.currentUser) {
    if (path === '/login' || path === '/register' || path === '/') {
      navigate('/teams', true)
      return
    }
    if (path === '/teams') {
      renderTeams(appState.renderVersion)
      return
    }
    const teamRoute = /^\/teams\/([^/]+)$/.exec(path)
    if (teamRoute) {
      renderTeamDetails(teamRoute[1], appState.renderVersion)
      return
    }
    const taskRoute = /^\/teams\/([^/]+)\/projects\/([^/]+)\/tasks\/([^/]+)$/.exec(path)
    if (taskRoute) {
      renderTaskDetails(taskRoute[1], taskRoute[2], taskRoute[3], appState.renderVersion)
      return
    }
    const projectRoute = /^\/teams\/([^/]+)\/projects\/([^/]+)$/.exec(path)
    if (projectRoute) {
      renderProjectDetails(projectRoute[1], projectRoute[2], appState.renderVersion)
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
  appState.sessionInitialized = false
  appState.sessionError = null
  render()

  try {
    appState.currentUser = await api.getCurrentUser()
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) {
      appState.currentUser = null
    } else {
      appState.sessionError = error
    }
  } finally {
    appState.sessionInitialized = true
    render()
  }
}

export function startApplication(): void {
  configureNavigation(render)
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
}
