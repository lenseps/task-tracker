import { api } from '../../api/client'
import type { TaskSearchFilters, TeamMemberResponse } from '../../api/types'
import type { PageContext } from '../../app/page-context'
import { renderTaskList } from '../../components/renderers'
import { clearError, showError } from '../../utils/dom'
import { readTaskRequest, renderAssigneeOptions } from '../../utils/format'

export interface ProjectTasksController {
  load(filters?: TaskSearchFilters, hasFilters?: boolean): Promise<void>
  setMembers(members: TeamMemberResponse[]): void
}

export function initializeProjectTasks(
  context: PageContext,
  teamId: string,
  projectId: string,
): ProjectTasksController {
  const root = context.root
  const panel = root.querySelector<HTMLElement>('#task-create-panel')
  const toggle = root.querySelector<HTMLButtonElement>('#toggle-create-task')
  const form = root.querySelector<HTMLFormElement>('#create-task-form')
  const formError = root.querySelector<HTMLElement>('#create-task-error')
  const state = root.querySelector<HTMLElement>('#project-tasks-state')
  const list = root.querySelector<HTMLElement>('#project-task-list')
  const error = root.querySelector<HTMLElement>('#project-tasks-error')
  const retry = root.querySelector<HTMLButtonElement>('#retry-project-tasks')
  const submit = form?.querySelector<HTMLButtonElement>('button[type="submit"]')
  if ([panel, toggle, form, formError, state, list, error, retry, submit].some((item) => !item)) {
    throw new Error('The project task template is incomplete.')
  }

  let members: TeamMemberResponse[] = []
  let currentFilters: TaskSearchFilters = { projectId }
  let hasFilters = false
  let loadVersion = 0

  const setMembers = (value: TeamMemberResponse[]): void => {
    members = value
    const assignee = form!.querySelector<HTMLSelectElement>('select[name="assigneeId"]')
    if (assignee) assignee.innerHTML = renderAssigneeOptions(members, null)
  }

  const setFormVisible = (visible: boolean): void => {
    panel!.hidden = !visible
    toggle!.setAttribute('aria-expanded', String(visible))
    if (visible) panel!.querySelector<HTMLInputElement>('input[name="title"]')?.focus()
  }

  const load = async (
    filters: TaskSearchFilters = currentFilters,
    filtered = hasFilters,
  ): Promise<void> => {
    currentFilters = filters
    hasFilters = filtered
    const currentLoad = ++loadVersion
    state!.hidden = false
    state!.innerHTML = '<span class="loading-dot"></span> Loading tasks…'
    list!.hidden = true
    retry!.hidden = true
    clearError(error!)
    try {
      const response = await api.searchTasks(currentFilters)
      if (!context.isActive() || currentLoad !== loadVersion) return
      state!.hidden = true
      if (response.tasks.length === 0) {
        state!.innerHTML = hasFilters
          ? '<div class="empty-state"><h3>No tasks match these filters.</h3><p>Adjust a filter or reset the search to see more tasks.</p></div>'
          : '<div class="empty-state"><h3>This project doesn’t have any tasks yet.</h3></div>'
        state!.hidden = false
        return
      }
      list!.innerHTML = renderTaskList(
        response.tasks,
        teamId,
        projectId,
        members,
        context.user.id,
      )
      list!.hidden = false
    } catch (loadError) {
      if (context.onSessionExpired(loadError) || !context.isActive() || currentLoad !== loadVersion) return
      state!.hidden = true
      showError(error!, loadError)
      retry!.hidden = false
    }
  }

  toggle!.addEventListener('click', () => {
    setFormVisible(Boolean(panel!.hidden))
    clearError(formError!)
  })
  root.querySelector('#close-create-task')?.addEventListener('click', () => setFormVisible(false))
  root.querySelector('#cancel-create-task')?.addEventListener('click', () => {
    form!.reset()
    clearError(formError!)
    setFormVisible(false)
  })
  form!.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!form!.reportValidity()) return
    clearError(formError!)
    const request = readTaskRequest(new FormData(form!), formError!)
    if (!request) return
    submit!.disabled = true
    void api.createTask(projectId, request)
      .then(async () => {
        if (!context.isActive()) return
        form!.reset()
        setFormVisible(false)
        await load()
      })
      .catch((createError: unknown) => {
        if (!context.onSessionExpired(createError) && context.isActive()) showError(formError!, createError)
      })
      .finally(() => {
        submit!.disabled = false
      })
  })
  retry!.addEventListener('click', () => void load())

  return { load, setMembers }
}
