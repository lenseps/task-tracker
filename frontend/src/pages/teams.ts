import { api } from '../api/client'
import { app } from '../app/root'
import { navigate } from '../app/navigation'
import { appState } from '../app/state'
import { clearError, escapeHtml, showError } from '../utils/dom'
import { redirectForExpiredSession } from '../utils/session'
import { renderTeamCards } from '../components/renderers'
import { renderWorkspaceHeader } from '../components/workspace-header'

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

export function renderTeams(version: number): void {
  app.innerHTML = `
    <div class="app-shell">
${renderWorkspaceHeader()}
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
        if (version !== appState.renderVersion) return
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
        appState.currentUser = null
        appState.authNotice = null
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
    if (version !== appState.renderVersion || !state.isConnected || !grid.isConnected) return
    if (response.teams.length === 0) {
      showTeamState('You haven’t joined a team yet. Create one to get started.')
      return
    }

    state.hidden = true
    grid.innerHTML = renderTeamCards(response.teams)
    grid.hidden = false
  } catch (error) {
    if (version !== appState.renderVersion) return
    if (redirectForExpiredSession(error)) return
    state.hidden = true
    showError(pageError, error)
  }
}
