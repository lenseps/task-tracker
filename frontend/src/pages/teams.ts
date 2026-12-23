import { api } from '../api/client'
import { bindLogout } from '../app/actions'
import type { PageContext } from '../app/page-context'
import { renderTeamCards } from '../components/renderers'
import { mountWorkspaceHeader } from '../components/workspace-header'
import { clearError, showError } from '../utils/dom'
import dashboardTemplate from '../templates/teams/dashboard.html?raw'

export function renderTeams(context: PageContext): void {
  const { root } = context
  root.innerHTML = dashboardTemplate
  mountWorkspaceHeader(root, context.user)
  bindLogout(context, '#team-page-error')

  const teamError = root.querySelector<HTMLElement>('#team-page-error')
  const formError = root.querySelector<HTMLElement>('#team-form-error')
  const panel = root.querySelector<HTMLElement>('#create-team-panel')
  const toggle = root.querySelector<HTMLButtonElement>('#toggle-team-form')
  const form = root.querySelector<HTMLFormElement>('#create-team-form')
  const submit = form?.querySelector<HTMLButtonElement>('button[type="submit"]')
  const state = root.querySelector<HTMLElement>('#team-state')
  const grid = root.querySelector<HTMLElement>('#team-grid')
  if ([teamError, formError, panel, toggle, form, submit, state, grid].some((item) => !item)) {
    throw new Error('The teams dashboard template is incomplete.')
  }

  const setFormVisible = (visible: boolean): void => {
    panel!.hidden = !visible
    toggle!.setAttribute('aria-expanded', String(visible))
    if (visible) panel!.querySelector<HTMLInputElement>('input[name="name"]')?.focus()
  }
  const loadTeams = async (): Promise<void> => {
    try {
      const response = await api.getTeams()
      if (!context.isActive()) return
      clearError(teamError!)
      if (response.teams.length === 0) {
        state!.innerHTML = '<div class="empty-state"><span class="empty-state__icon" aria-hidden="true">✦</span><h3>You haven’t joined a team yet. Create one to get started.</h3></div>'
        state!.hidden = false
        grid!.hidden = true
        return
      }
      state!.hidden = true
      grid!.innerHTML = renderTeamCards(response.teams)
      grid!.hidden = false
    } catch (error) {
      if (context.onSessionExpired(error) || !context.isActive()) return
      state!.hidden = true
      showError(teamError!, error)
    }
  }

  toggle!.addEventListener('click', () => {
    setFormVisible(Boolean(panel!.hidden))
    clearError(formError!)
  })
  root.querySelector('#close-team-form')?.addEventListener('click', () => setFormVisible(false))
  root.querySelector('#cancel-team-form')?.addEventListener('click', () => {
    form!.reset()
    clearError(formError!)
    setFormVisible(false)
  })
  form!.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!form!.reportValidity()) return
    clearError(formError!)
    clearError(teamError!)
    const values = new FormData(form!)
    const name = String(values.get('name') ?? '').trim()
    const description = String(values.get('description') ?? '').trim()
    if (!name || !description) {
      showError(formError!, new Error('Team name and description are required.'))
      return
    }
    submit!.disabled = true
    void api.createTeam(name, description)
      .then(async () => {
        if (!context.isActive()) return
        form!.reset()
        setFormVisible(false)
        await loadTeams()
      })
      .catch((error: unknown) => {
        if (!context.onSessionExpired(error) && context.isActive()) showError(formError!, error)
      })
      .finally(() => {
        submit!.disabled = false
      })
  })

  void loadTeams()
}
