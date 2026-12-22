import { api, ApiError } from '../api/client'
import type { LabelResponse, TeamMemberResponse } from '../api/types'
import { app } from '../app/root'
import { navigate } from '../app/navigation'
import { appState } from '../app/state'
import { clearError, escapeHtml, showError } from '../utils/dom'
import { redirectForExpiredSession } from '../utils/session'
import { applyLabelSwatches, renderMemberList, renderProjectCards, renderTeamLabelCards } from '../components/renderers'
import { renderWorkspaceHeader } from '../components/workspace-header'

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
    if (version !== appState.renderVersion || !state.isConnected || !grid.isConnected) return
    if (response.projects.length === 0) {
      state.innerHTML = '<div class="empty-state"><h3>This team doesn’t have any projects yet.</h3><p>Create a project to get started.</p></div>'
      return
    }

    state.hidden = true
    grid.innerHTML = renderProjectCards(teamId, response.projects)
    grid.hidden = false
  } catch (error) {
    if (version !== appState.renderVersion) return
    if (redirectForExpiredSession(error)) return
    state.hidden = true
    showError(projectsError, error)
  }
}

export function renderTeamDetails(teamId: string, version: number): void {
  app.innerHTML = `
    <div class="app-shell">
${renderWorkspaceHeader()}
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
        <section id="team-labels-section" class="team-labels-section" hidden aria-labelledby="team-labels-title">
          <div class="section-heading">
            <div>
              <h2 id="team-labels-title">Labels</h2>
              <p>Labels available across this team’s tasks.</p>
            </div>
            <button class="button button--primary" id="toggle-label-form" type="button" hidden aria-expanded="false">
              <span aria-hidden="true">＋</span> New label
            </button>
          </div>
          <div id="label-form-error" hidden></div>
          <section class="label-form-panel" id="label-form-panel" hidden aria-labelledby="label-form-title">
            <div class="panel-heading">
              <div>
                <span class="eyebrow">Owner controls</span>
                <h2 id="label-form-title">Create a label</h2>
              </div>
              <button class="icon-button" id="close-label-form" type="button" aria-label="Close label form">×</button>
            </div>
            <form id="label-form" class="team-form">
              <label class="field">
                <span>Name</span>
                <input name="name" type="text" maxlength="100" required />
              </label>
              <label class="field">
                <span>Color</span>
                <input name="color" type="text" maxlength="32" placeholder="For example, #8b5cf6" required />
              </label>
              <div class="form-actions">
                <button class="button button--quiet" id="cancel-label-form" type="button">Cancel</button>
                <button class="button button--primary" id="label-form-submit" type="submit">Create label</button>
              </div>
            </form>
          </section>
          <div id="team-labels-error" hidden></div>
          <button class="button button--quiet button--small" id="retry-team-labels" type="button" hidden>
            Retry loading labels
          </button>
          <div id="team-labels-state" class="team-state" role="status" aria-live="polite">
            <span class="loading-dot"></span> Loading labels…
          </div>
          <div id="team-label-list" class="team-label-list" hidden></div>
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
        appState.currentUser = null
        appState.authNotice = null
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
        if (version !== appState.renderVersion) return
        addMemberForm.reset()
        await refreshTeamMembers(teamId, version)
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === appState.renderVersion && addMemberError.isConnected) showError(addMemberError, error)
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
        if (version !== appState.renderVersion) return
        createProjectForm.reset()
        setProjectFormVisible(false)
        await loadTeamProjects(teamId, version)
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === appState.renderVersion && createProjectError.isConnected) showError(createProjectError, error)
      })
      .finally(() => {
        if (submitButton?.isConnected) submitButton.disabled = false
      })
  })

  let teamLabels: LabelResponse[] = []
  let teamLabelsLoaded = false
  let currentTeamRole: TeamMemberResponse['role'] | null = null
  let editingLabelId: string | null = null
  let labelFormSubmitting = false
  const teamLabelList = app.querySelector<HTMLElement>('#team-label-list')
  const teamLabelsState = app.querySelector<HTMLElement>('#team-labels-state')
  const teamLabelsError = app.querySelector<HTMLElement>('#team-labels-error')
  const retryTeamLabelsButton = app.querySelector<HTMLButtonElement>('#retry-team-labels')
  const labelFormPanel = app.querySelector<HTMLElement>('#label-form-panel')
  const labelForm = app.querySelector<HTMLFormElement>('#label-form')
  const labelFormError = app.querySelector<HTMLElement>('#label-form-error')
  const labelFormToggle = app.querySelector<HTMLButtonElement>('#toggle-label-form')
  const labelFormTitle = app.querySelector<HTMLElement>('#label-form-title')
  const labelFormSubmit = app.querySelector<HTMLButtonElement>('#label-form-submit')

  const setLabelFormVisible = (visible: boolean): void => {
    if (!labelFormPanel || !labelFormToggle) return
    labelFormPanel.hidden = !visible
    labelFormToggle.setAttribute('aria-expanded', String(visible))
    if (visible) labelFormPanel.querySelector<HTMLInputElement>('input[name="name"]')?.focus()
    if (!visible) {
      editingLabelId = null
      labelForm?.reset()
      if (labelFormError) clearError(labelFormError)
    }
  }

  const openLabelForm = (label: LabelResponse | null): void => {
    if (currentTeamRole !== 'Owner' || !labelForm || !labelFormTitle || !labelFormSubmit) return
    editingLabelId = label?.id ?? null
    labelForm.reset()
    const nameInput = labelForm.querySelector<HTMLInputElement>('input[name="name"]')
    const colorInput = labelForm.querySelector<HTMLInputElement>('input[name="color"]')
    if (nameInput) nameInput.value = label?.name ?? ''
    if (colorInput) colorInput.value = label?.color ?? ''
    labelFormTitle.textContent = label ? 'Edit label' : 'Create a label'
    labelFormSubmit.textContent = label ? 'Save changes' : 'Create label'
    if (labelFormError) clearError(labelFormError)
    setLabelFormVisible(true)
  }

  labelFormToggle?.addEventListener('click', () => {
    if (labelFormPanel?.hidden) openLabelForm(null)
    else setLabelFormVisible(false)
  })
  app.querySelector<HTMLButtonElement>('#close-label-form')?.addEventListener('click', () => {
    setLabelFormVisible(false)
  })
  app.querySelector<HTMLButtonElement>('#cancel-label-form')?.addEventListener('click', () => {
    setLabelFormVisible(false)
  })
  retryTeamLabelsButton?.addEventListener('click', () => {
    void loadTeamLabels(teamId, version)
  })
  teamLabelList?.addEventListener('click', (event) => {
    if (currentTeamRole !== 'Owner' || !(event.target instanceof Element)) return
    const button = event.target.closest<HTMLButtonElement>('[data-edit-label-id]')
    const labelId = button?.dataset.editLabelId
    const label = teamLabels.find((item) => item.id.toLowerCase() === labelId?.toLowerCase())
    if (label) openLabelForm(label)
  })

  labelForm?.addEventListener('submit', (event) => {
    event.preventDefault()
    if (labelFormSubmitting || !labelForm.reportValidity() || !labelFormError) return
    clearError(labelFormError)
    const values = new FormData(labelForm)
    const name = String(values.get('name') ?? '').trim()
    const color = String(values.get('color') ?? '').trim()
    if (!name || !color) {
      showError(labelFormError, new Error('Label name and color are required.'))
      return
    }
    if (name.length > 100 || color.length > 32) {
      showError(labelFormError, new Error('Label name or color exceeds the allowed length.'))
      return
    }

    const submitButton = labelForm.querySelector<HTMLButtonElement>('button[type="submit"]')
    labelFormSubmitting = true
    if (submitButton) submitButton.disabled = true
    const request = editingLabelId
      ? api.updateLabel(editingLabelId, name, color)
      : api.createLabel(teamId, name, color)
    void request
      .then(async () => {
        if (version !== appState.renderVersion) return
        setLabelFormVisible(false)
        await loadTeamLabels(teamId, version)
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === appState.renderVersion && labelFormError.isConnected) showError(labelFormError, error)
      })
      .finally(() => {
        labelFormSubmitting = false
        if (submitButton?.isConnected) submitButton.disabled = false
      })
  })

  function renderTeamLabelList(): void {
    if (!teamLabelList || !teamLabelsState) return
    if (teamLabels.length === 0) {
      teamLabelList.replaceChildren()
      teamLabelList.hidden = true
      teamLabelsState.innerHTML = '<div class="empty-state"><h3>No labels yet.</h3><p>Labels help organize tasks across this team.</p></div>'
      teamLabelsState.hidden = false
      return
    }

    teamLabelsState.hidden = true
    teamLabelList.innerHTML = renderTeamLabelCards(teamLabels, currentTeamRole === 'Owner')
    teamLabelList.hidden = false
    applyLabelSwatches(teamLabelList)
  }

  async function loadTeamLabels(teamId: string, version: number): Promise<void> {
    if (!teamLabelList || !teamLabelsState || !teamLabelsError || !retryTeamLabelsButton) return
    teamLabelsState.hidden = false
    teamLabelsState.innerHTML = '<span class="loading-dot"></span> Loading labels…'
    teamLabelList.hidden = true
    clearError(teamLabelsError)
    retryTeamLabelsButton.hidden = true
    try {
      const response = await api.getTeamLabels(teamId)
      if (version !== appState.renderVersion || !teamLabelsState.isConnected) return
      teamLabels = response.labels
      teamLabelsLoaded = true
      renderTeamLabelList()
    } catch (error) {
      if (version !== appState.renderVersion) return
      if (redirectForExpiredSession(error)) return
      teamLabelsState.hidden = true
      showError(teamLabelsError, error)
      retryTeamLabelsButton.hidden = false
    }
  }

  const membersList = app.querySelector<HTMLElement>('#team-members-list')
  membersList?.addEventListener('click', (event) => {
    if (!(event.target instanceof Element)) return
    const button = event.target.closest<HTMLButtonElement>('[data-remove-member]')
    const userId = button?.dataset.removeMember
    if (!button || !userId) return
    const member = displayedMembers.find((item) => item.userId === userId)
    if (!member || member.userId.toLowerCase() === appState.currentUser?.id.toLowerCase()) return
    const memberName = member.userName || member.email || 'this member'
    if (!window.confirm(`Remove ${memberName} from this team?`)) return

    button.disabled = true
    const membersError = app.querySelector<HTMLElement>('#members-error')
    if (membersError) clearError(membersError)
    void api.removeTeamMember(teamId, userId)
      .then(() => refreshTeamMembers(teamId, version))
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === appState.renderVersion && membersError?.isConnected) showError(membersError, error)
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
      if (version !== appState.renderVersion) return
      displayedMembers = response.members
      updateTeamMembers(displayedMembers)
    } catch (error) {
      if (version !== appState.renderVersion) return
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
      if (version !== appState.renderVersion || !detailsState.isConnected) return

      const name = app.querySelector<HTMLElement>('#team-name')
      const description = app.querySelector<HTMLElement>('#team-description')
      const details = app.querySelector<HTMLElement>('#team-details-content')
      const projectsSection = app.querySelector<HTMLElement>('#team-projects-section')
      const membersSection = app.querySelector<HTMLElement>('#team-members-section')
      const labelsSection = app.querySelector<HTMLElement>('#team-labels-section')
      if (!name || !description || !details || !projectsSection || !membersSection || !labelsSection) return

      name.textContent = team.name
      description.textContent = team.description || 'No description provided.'
      details.hidden = false
      detailsState.hidden = true
      projectsSection.hidden = false
      labelsSection.hidden = false
      membersSection.hidden = false
      displayedMembers = memberResponse.members
      updateTeamMembers(displayedMembers)
      void loadTeamLabels(teamId, version)
    } catch (error) {
      if (version !== appState.renderVersion) return
      if (redirectForExpiredSession(error)) return
      detailsState.hidden = true
      showError(pageError, error)
    }
  }

  function updateTeamMembers(members: TeamMemberResponse[]): void {
    const member = members.find((item) => item.userId.toLowerCase() === appState.currentUser?.id.toLowerCase())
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
    const labelToggle = app.querySelector<HTMLButtonElement>('#toggle-label-form')
    const labelPanel = app.querySelector<HTMLElement>('#label-form-panel')
    if (!role || !list || !count || !addMemberPanel || !createProjectButton || !createProjectPanel || !labelToggle || !labelPanel) return

    currentTeamRole = member.role
    role.innerHTML = `<span class="role-badge role-badge--${member.role === 'Owner' ? 'owner' : 'member'}">${escapeHtml(member.role)}</span>`
    count.textContent = `${members.length} ${members.length === 1 ? 'person' : 'people'} in this team`
    addMemberPanel.hidden = member.role !== 'Owner'
    createProjectButton.hidden = member.role !== 'Owner'
    labelToggle.hidden = member.role !== 'Owner'
    if (member.role !== 'Owner') createProjectPanel.hidden = true
    if (member.role !== 'Owner') setLabelFormVisible(false)
    list.innerHTML = renderMemberList(members, member.role === 'Owner')
    const membersError = app.querySelector<HTMLElement>('#members-error')
    if (membersError) clearError(membersError)
    if (teamLabelsLoaded) renderTeamLabelList()
  }
}
