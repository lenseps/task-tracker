import { api, ApiError } from '../api/client'
import type { ProjectResponse, TaskResponse, TeamMemberResponse } from '../api/types'
import { bindLogout } from '../app/actions'
import type { PageContext } from '../app/page-context'
import { mountWorkspaceHeader } from '../components/workspace-header'
import { showError, escapeHtml } from '../utils/dom'
import { formatDate, formatTaskStatus, formatTimestamp, memberDisplayName } from '../utils/format'
import { mountTemplate, renderTemplate } from '../utils/template'
import pageTemplate from '../templates/task/page.html?raw'
import editorTemplate from '../templates/task/editor.html?raw'
import labelsTemplate from '../templates/task/labels.html?raw'
import commentsTemplate from '../templates/task/comments.html?raw'
import { initializeTaskComments } from './task/comments'
import type { TaskPageContext } from './task/context'
import { initializeTaskEditor } from './task/editor'
import { initializeTaskLabels } from './task/labels'

export function renderTaskDetails(
  teamId: string,
  projectId: string,
  taskId: string,
  context: PageContext,
): void {
  const { root } = context
  root.innerHTML = renderTemplate(pageTemplate, {
    teamId: encodeURIComponent(teamId),
    projectId: encodeURIComponent(projectId),
  })
  mountWorkspaceHeader(root, context.user)
  mountTemplate(root, '[data-template="editor"]', editorTemplate)
  mountTemplate(root, '[data-template="labels"]', labelsTemplate)
  mountTemplate(root, '[data-template="comments"]', commentsTemplate)
  bindLogout(context, '#task-page-error')

  const loading = root.querySelector<HTMLElement>('#task-loading')
  const pageError = root.querySelector<HTMLElement>('#task-page-error')
  if (!loading || !pageError) throw new Error('The task page template is incomplete.')

  let project: ProjectResponse | null = null
  let task: TaskResponse | null = null
  let members: TeamMemberResponse[] = []

  const taskContext: TaskPageContext = {
    ...context,
    teamId,
    projectId,
    taskId,
    getTask: () => task,
    getMembers: () => members,
    updateTaskView,
    refreshTaskDetails,
  }
  initializeTaskEditor(taskContext)
  const comments = initializeTaskComments(taskContext)
  const labels = initializeTaskLabels(taskContext)
  void loadTask()

  function updateTaskView(value: TaskResponse): void {
    task = value
    root.querySelector<HTMLElement>('#task-title')!.textContent = value.title
    root.querySelector<HTMLElement>('#task-description')!.textContent =
      value.description || 'No description provided.'
    root.querySelector<HTMLElement>('#task-status')!.innerHTML =
      `<span class="task-status-badge task-status-badge--${value.status.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase()}">${escapeHtml(formatTaskStatus(value.status))}</span>`
    root.querySelector<HTMLElement>('#task-assignee')!.textContent = value.assigneeId
      ? memberDisplayName(members, value.assigneeId, context.user.id)
      : 'Unassigned'
    root.querySelector<HTMLElement>('#task-author')!.textContent =
      memberDisplayName(members, value.createdById, context.user.id)
    root.querySelector<HTMLElement>('#task-due-date')!.textContent =
      value.dueDate ? formatDate(value.dueDate) || 'Date unavailable' : 'No due date'
    root.querySelector<HTMLElement>('#task-created-at')!.textContent = formatTimestamp(value.createdAt)
    root.querySelector<HTMLElement>('#task-updated-at')!.textContent = formatTimestamp(value.updatedAt)
  }

  async function loadTask(): Promise<void> {
    try {
      const projectsResponse = await api.getTeamProjects(teamId)
      if (!context.isActive()) return
      project = projectsResponse.projects.find((item) =>
        item.id.toLowerCase() === projectId.toLowerCase() &&
        item.teamId.toLowerCase() === teamId.toLowerCase(),
      ) ?? null
      if (!project) throw new ApiError(404, 'The project was not found in this team.')

      const [tasksResponse, membersResponse] = await Promise.all([
        api.getProjectTasks(projectId),
        api.getTeamMembers(teamId),
      ])
      if (!context.isActive()) return
      task = tasksResponse.tasks.find((item) => item.id.toLowerCase() === taskId.toLowerCase()) ?? null
      if (!task) throw new ApiError(404, 'The task was not found in this project.')
      members = membersResponse.members

      root.querySelector<HTMLElement>('#task-project-name')!.textContent = project.name
      const backLink = root.querySelector<HTMLAnchorElement>('.back-link')
      if (backLink) backLink.setAttribute('aria-label', `Back to ${project.name}`)
      root.querySelector<HTMLElement>('#task-controls')!.hidden = false
      updateTaskView(task)
      root.querySelector<HTMLElement>('#task-content')!.hidden = false
      loading!.hidden = true
      void labels.load()
      void comments.load()
    } catch (error) {
      if (context.onSessionExpired(error) || !context.isActive()) return
      loading!.hidden = true
      showError(pageError!, error)
    }
  }

  async function refreshTaskDetails(): Promise<void> {
    const response = await api.getProjectTasks(projectId)
    const updatedTask = response.tasks.find((item) => item.id.toLowerCase() === taskId.toLowerCase())
    if (!updatedTask) throw new ApiError(404, 'The task was not found in this project.')
    updateTaskView(updatedTask)
  }
}
