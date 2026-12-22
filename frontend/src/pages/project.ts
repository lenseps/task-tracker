import { api, ApiError } from '../api/client'
import type { LabelResponse, ProjectResponse, TaskSearchFilters, TeamMemberResponse } from '../api/types'
import { app } from '../app/root'
import { navigate } from '../app/navigation'
import { appState } from '../app/state'
import { clearError, escapeHtml, showError } from '../utils/dom'
import { redirectForExpiredSession } from '../utils/session'
import { isTaskStatus, formatTaskStatus, memberDisplayName, readTaskRequest, renderAssigneeOptions, toDateFilterBoundary } from '../utils/format'
import { renderTaskList } from '../components/renderers'
import { renderWorkspaceHeader } from '../components/workspace-header'

export function renderProjectDetails(teamId: string, projectId: string, version: number): void {
  type TaskFilterValues = {
    search: string
    status: string
    assigneeId: string
    labelId: string
    dueDateFrom: string
    dueDateTo: string
  }

  app.innerHTML = `
    <div class="app-shell">
${renderWorkspaceHeader()}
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
            <section class="task-search-panel" aria-labelledby="task-search-title">
              <div class="task-search-panel__heading">
                <div>
                  <h3 id="task-search-title">Find tasks</h3>
                  <p>Search titles or narrow this project’s task list.</p>
                </div>
              </div>
              <div id="task-filter-error" hidden></div>
              <div id="task-filter-options-error" hidden></div>
              <form id="task-filter-form" class="task-filter-form">
                <label class="field task-filter-form__search">
                  <span>Title search</span>
                  <input name="search" type="search" placeholder="Search task titles" />
                </label>
                <label class="field">
                  <span>Status</span>
                  <select name="status">
                    <option value="">Any status</option>
                    <option value="ToDo">To do</option>
                    <option value="InProgress">In progress</option>
                    <option value="InReview">In review</option>
                    <option value="Done">Done</option>
                  </select>
                </label>
                <label class="field">
                  <span>Assignee</span>
                  <select name="assigneeId">
                    <option value="">Any assignee</option>
                  </select>
                </label>
                <label class="field">
                  <span>Label</span>
                  <select name="labelId" disabled>
                    <option value="">Loading labels…</option>
                  </select>
                </label>
                <label class="field">
                  <span>Due on or after</span>
                  <input name="dueDateFrom" type="date" />
                </label>
                <label class="field">
                  <span>Due on or before</span>
                  <input name="dueDateTo" type="date" />
                </label>
                <div class="task-filter-form__actions">
                  <button class="button button--primary" type="submit">Apply filters</button>
                  <button class="button button--quiet" id="reset-task-filters" type="button">Reset all</button>
                </div>
              </form>
              <div id="active-task-filters" class="active-task-filters" aria-live="polite" hidden></div>
            </section>
            <div id="project-tasks-error" hidden></div>
            <button class="button button--quiet button--small" id="retry-project-tasks" type="button" hidden>
              Retry loading tasks
            </button>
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

  let project: ProjectResponse | null = null
  let teamMembers: TeamMemberResponse[] = []
  let teamLabels: LabelResponse[] = []
  let activeTaskFilters: TaskFilterValues = {
    search: '',
    status: '',
    assigneeId: '',
    labelId: '',
    dueDateFrom: '',
    dueDateTo: '',
  }
  let activeTaskQuery: TaskSearchFilters = { projectId }
  let taskSearchVersion = 0
  const editPanel = app.querySelector<HTMLElement>('#edit-project-panel')
  const editToggle = app.querySelector<HTMLButtonElement>('#edit-project-toggle')
  const editForm = app.querySelector<HTMLFormElement>('#edit-project-form')
  const feedback = app.querySelector<HTMLElement>('#project-feedback')
  const taskCreatePanel = app.querySelector<HTMLElement>('#task-create-panel')
  const taskCreateToggle = app.querySelector<HTMLButtonElement>('#toggle-create-task')
  const taskCreateForm = app.querySelector<HTMLFormElement>('#create-task-form')
  const taskCreateError = app.querySelector<HTMLElement>('#create-task-error')
  const taskFilterForm = app.querySelector<HTMLFormElement>('#task-filter-form')
  const taskFilterError = app.querySelector<HTMLElement>('#task-filter-error')
  const taskFilterOptionsError = app.querySelector<HTMLElement>('#task-filter-options-error')
  const activeTaskFilterList = app.querySelector<HTMLElement>('#active-task-filters')
  const retryProjectTasksButton = app.querySelector<HTMLButtonElement>('#retry-project-tasks')

  const readTaskFilterValues = (): TaskFilterValues => {
    const values = new FormData(taskFilterForm ?? undefined)
    return {
      search: String(values.get('search') ?? '').trim(),
      status: String(values.get('status') ?? ''),
      assigneeId: String(values.get('assigneeId') ?? ''),
      labelId: String(values.get('labelId') ?? ''),
      dueDateFrom: String(values.get('dueDateFrom') ?? ''),
      dueDateTo: String(values.get('dueDateTo') ?? ''),
    }
  }

  const populateTaskFilterForm = (filters: TaskFilterValues): void => {
    if (!taskFilterForm) return
    const search = taskFilterForm.querySelector<HTMLInputElement>('input[name="search"]')
    const status = taskFilterForm.querySelector<HTMLSelectElement>('select[name="status"]')
    const assignee = taskFilterForm.querySelector<HTMLSelectElement>('select[name="assigneeId"]')
    const label = taskFilterForm.querySelector<HTMLSelectElement>('select[name="labelId"]')
    const dueDateFrom = taskFilterForm.querySelector<HTMLInputElement>('input[name="dueDateFrom"]')
    const dueDateTo = taskFilterForm.querySelector<HTMLInputElement>('input[name="dueDateTo"]')
    if (search) search.value = filters.search
    if (status) status.value = filters.status
    if (assignee) assignee.value = filters.assigneeId
    if (label) label.value = filters.labelId
    if (dueDateFrom) dueDateFrom.value = filters.dueDateFrom
    if (dueDateTo) dueDateTo.value = filters.dueDateTo
  }

  const renderActiveTaskFilters = (): void => {
    if (!activeTaskFilterList) return
    const entries: Array<{ field: keyof TaskFilterValues; label: string; value: string }> = []
    if (activeTaskFilters.search) {
      entries.push({ field: 'search', label: 'Title', value: activeTaskFilters.search })
    }
    if (activeTaskFilters.status) {
      entries.push({
        field: 'status',
        label: 'Status',
        value: isTaskStatus(activeTaskFilters.status)
          ? formatTaskStatus(activeTaskFilters.status)
          : activeTaskFilters.status,
      })
    }
    if (activeTaskFilters.assigneeId) {
      const member = teamMembers.find((item) => item.userId === activeTaskFilters.assigneeId)
      entries.push({
        field: 'assigneeId',
        label: 'Assignee',
        value: member?.userName || member?.email || 'Team member',
      })
    }
    if (activeTaskFilters.labelId) {
      const label = teamLabels.find((item) => item.id === activeTaskFilters.labelId)
      entries.push({ field: 'labelId', label: 'Label', value: label?.name ?? 'Team label' })
    }
    if (activeTaskFilters.dueDateFrom) {
      entries.push({
        field: 'dueDateFrom',
        label: 'Due from',
        value: activeTaskFilters.dueDateFrom,
      })
    }
    if (activeTaskFilters.dueDateTo) {
      entries.push({
        field: 'dueDateTo',
        label: 'Due through',
        value: activeTaskFilters.dueDateTo,
      })
    }

    activeTaskFilterList.innerHTML = entries.map((entry) => `
      <span class="active-task-filter">
        <span>${escapeHtml(entry.label)}: ${escapeHtml(entry.value)}</span>
        <button
          type="button"
          data-clear-task-filter="${entry.field}"
          aria-label="Clear ${escapeHtml(entry.label)} filter"
        >×</button>
      </span>
    `).join('')
    activeTaskFilterList.hidden = entries.length === 0
  }

  const buildTaskSearchQuery = (filters: TaskFilterValues): TaskSearchFilters | null => {
    if (taskFilterError) clearError(taskFilterError)
    let dueDateFrom: string | undefined
    let dueDateTo: string | undefined
    if (filters.status && !isTaskStatus(filters.status)) {
      if (taskFilterError) showError(taskFilterError, new Error('Choose a valid task status.'))
      return null
    }
    if (filters.dueDateFrom) {
      dueDateFrom = toDateFilterBoundary(filters.dueDateFrom, false) ?? undefined
      if (!dueDateFrom) {
        if (taskFilterError) showError(taskFilterError, new Error('Enter a valid start date.'))
        return null
      }
    }
    if (filters.dueDateTo) {
      dueDateTo = toDateFilterBoundary(filters.dueDateTo, true) ?? undefined
      if (!dueDateTo) {
        if (taskFilterError) showError(taskFilterError, new Error('Enter a valid end date.'))
        return null
      }
    }
    if (filters.dueDateFrom && filters.dueDateTo && filters.dueDateFrom > filters.dueDateTo) {
      if (taskFilterError) {
        showError(taskFilterError, new Error('The start date must be on or before the end date.'))
      }
      return null
    }

    const query: TaskSearchFilters = { projectId }
    if (filters.status && isTaskStatus(filters.status)) query.status = filters.status
    if (filters.assigneeId) query.assigneeId = filters.assigneeId
    if (filters.labelId) query.labelId = filters.labelId
    if (dueDateFrom) query.dueDateFrom = dueDateFrom
    if (dueDateTo) query.dueDateTo = dueDateTo
    if (filters.search) query.search = filters.search
    return query
  }

  const applyTaskFilters = (filters: TaskFilterValues): void => {
    const query = buildTaskSearchQuery(filters)
    if (!query) return
    activeTaskFilters = filters
    activeTaskQuery = query
    renderActiveTaskFilters()
    void loadProjectTasks()
  }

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
        if (version !== appState.renderVersion) return
        taskCreateForm.reset()
        setTaskCreateFormVisible(false)
        await loadProjectTasks()
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === appState.renderVersion && taskCreateError.isConnected) showError(taskCreateError, error)
      })
      .finally(() => {
        if (submitButton?.isConnected) submitButton.disabled = false
      })
  })

  taskFilterForm?.addEventListener('submit', (event) => {
    event.preventDefault()
    applyTaskFilters(readTaskFilterValues())
  })
  app.querySelector<HTMLButtonElement>('#reset-task-filters')?.addEventListener('click', () => {
    taskFilterForm?.reset()
    applyTaskFilters({
      search: '',
      status: '',
      assigneeId: '',
      labelId: '',
      dueDateFrom: '',
      dueDateTo: '',
    })
  })
  activeTaskFilterList?.addEventListener('click', (event) => {
    if (!(event.target instanceof Element)) return
    const button = event.target.closest<HTMLButtonElement>('[data-clear-task-filter]')
    const field = button?.dataset.clearTaskFilter
    if (!field) return

    const filters = { ...activeTaskFilters }
    switch (field) {
      case 'search':
        filters.search = ''
        break
      case 'status':
        filters.status = ''
        break
      case 'assigneeId':
        filters.assigneeId = ''
        break
      case 'labelId':
        filters.labelId = ''
        break
      case 'dueDateFrom':
        filters.dueDateFrom = ''
        break
      case 'dueDateTo':
        filters.dueDateTo = ''
        break
      default:
        return
    }
    populateTaskFilterForm(filters)
    applyTaskFilters(filters)
  })
  retryProjectTasksButton?.addEventListener('click', () => {
    void loadProjectTasks()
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
        if (version !== appState.renderVersion) return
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
        if (version === appState.renderVersion && feedback?.isConnected) showError(feedback, error)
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
        if (version === appState.renderVersion) navigate(`/teams/${encodeURIComponent(teamId)}`)
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === appState.renderVersion && feedback.isConnected) showError(feedback, error)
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
      if (version !== appState.renderVersion || !loading.isConnected) return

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
      const assigneeFilter = taskFilterForm?.querySelector<HTMLSelectElement>('select[name="assigneeId"]')
      if (assigneeFilter) {
        assigneeFilter.innerHTML = [
          '<option value="">Any assignee</option>',
          ...teamMembers.map((member) =>
            `<option value="${escapeHtml(member.userId)}">${escapeHtml(memberDisplayName(teamMembers, member.userId))}</option>`,
          ),
        ].join('')
      }
      projectContent.hidden = false
      loading.hidden = true
      void loadTaskFilterLabels()
      void loadProjectTasks()
    } catch (error) {
      if (version !== appState.renderVersion) return
      if (redirectForExpiredSession(error)) return
      loading.hidden = true
      showError(pageError, error)
    }
  }

  async function loadTaskFilterLabels(): Promise<void> {
    const labelFilter = taskFilterForm?.querySelector<HTMLSelectElement>('select[name="labelId"]')
    if (!labelFilter) return
    labelFilter.disabled = true
    labelFilter.innerHTML = '<option value="">Loading labels…</option>'
    if (taskFilterOptionsError) clearError(taskFilterOptionsError)
    try {
      const response = await api.getTeamLabels(teamId)
      if (version !== appState.renderVersion || !labelFilter.isConnected) return
      teamLabels = response.labels
      labelFilter.innerHTML = [
        '<option value="">Any label</option>',
        ...teamLabels.map((label) =>
          `<option value="${escapeHtml(label.id)}">${escapeHtml(label.name)}</option>`,
        ),
      ].join('')
      labelFilter.disabled = false
    } catch (error) {
      if (version !== appState.renderVersion) return
      if (redirectForExpiredSession(error)) return
      labelFilter.innerHTML = '<option value="">Label filter unavailable</option>'
      if (taskFilterOptionsError) showError(taskFilterOptionsError, error)
    }
  }

  async function loadProjectTasks(): Promise<void> {
    const searchVersion = ++taskSearchVersion
    const state = app.querySelector<HTMLElement>('#project-tasks-state')
    const taskList = app.querySelector<HTMLElement>('#project-task-list')
    const tasksError = app.querySelector<HTMLElement>('#project-tasks-error')
    if (!state || !taskList || !tasksError || !retryProjectTasksButton) return

    state.hidden = false
    state.innerHTML = '<span class="loading-dot"></span> Loading tasks…'
    taskList.hidden = true
    retryProjectTasksButton.hidden = true
    clearError(tasksError)
    try {
      const response = await api.searchTasks(activeTaskQuery)
      if (version !== appState.renderVersion || searchVersion !== taskSearchVersion || !state.isConnected) return
      state.hidden = true
      if (response.tasks.length === 0) {
        state.innerHTML = Object.values(activeTaskFilters).some(Boolean)
          ? '<div class="empty-state"><h3>No tasks match these filters.</h3><p>Adjust a filter or reset the search to see more tasks.</p></div>'
          : '<div class="empty-state"><h3>This project doesn’t have any tasks yet.</h3></div>'
        state.hidden = false
        return
      }
      taskList.innerHTML = renderTaskList(response.tasks, teamId, projectId, teamMembers)
      taskList.hidden = false
    } catch (error) {
      if (version !== appState.renderVersion || searchVersion !== taskSearchVersion) return
      if (redirectForExpiredSession(error)) return
      state.hidden = true
      showError(tasksError, error)
      retryProjectTasksButton.hidden = false
    }
  }
}
