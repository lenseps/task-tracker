import { api, ApiError } from '../api/client'
import type { ProjectResponse } from '../api/types'
import { bindLogout } from '../app/actions'
import type { PageContext } from '../app/page-context'
import { mountWorkspaceHeader } from '../components/workspace-header'
import { showError } from '../utils/dom'
import { mountTemplate, renderTemplate } from '../utils/template'
import pageTemplate from '../templates/project/page.html?raw'
import editorTemplate from '../templates/project/editor.html?raw'
import taskCreateTemplate from '../templates/project/task-create.html?raw'
import taskSearchTemplate from '../templates/project/task-search.html?raw'
import { initializeProjectEditor } from './project/editor'
import { initializeProjectSearch } from './project/search'
import { initializeProjectTasks } from './project/tasks'

export function renderProjectDetails(
  teamId: string,
  projectId: string,
  context: PageContext,
): void {
  const { root } = context
  root.innerHTML = renderTemplate(pageTemplate, { teamId: encodeURIComponent(teamId) })
  mountWorkspaceHeader(root, context.user)
  mountTemplate(root, '[data-template="editor"]', editorTemplate)
  mountTemplate(root, '[data-template="task-create"]', taskCreateTemplate)
  mountTemplate(root, '[data-template="task-search"]', taskSearchTemplate)
  bindLogout(context, '#project-page-error')

  const loading = root.querySelector<HTMLElement>('#project-loading')
  const pageError = root.querySelector<HTMLElement>('#project-page-error')
  if (!loading || !pageError) throw new Error('The project page template is incomplete.')

  const tasks = initializeProjectTasks(context, teamId, projectId)
  const search = initializeProjectSearch(context, teamId, projectId, (query, hasFilters) => {
    void tasks.load(query, hasFilters)
  })

  void loadProject()

  async function loadProject(): Promise<void> {
    try {
      const [teamsResponse, projectsResponse, membersResponse] = await Promise.all([
        api.getTeams(),
        api.getTeamProjects(teamId),
        api.getTeamMembers(teamId),
      ])
      if (!context.isActive()) return

      const team = teamsResponse.teams.find((item) => item.id.toLowerCase() === teamId.toLowerCase())
      if (!team) throw new ApiError(404, 'This team is not available to your account.')
      const project: ProjectResponse | undefined = projectsResponse.projects.find((item) =>
        item.id.toLowerCase() === projectId.toLowerCase() &&
        item.teamId.toLowerCase() === teamId.toLowerCase(),
      )
      if (!project) throw new ApiError(404, 'The project was not found in this team.')

      root.querySelector<HTMLElement>('#project-team-name')!.textContent = team.name
      root.querySelector<HTMLElement>('#project-name')!.textContent = project.name
      root.querySelector<HTMLElement>('#project-description')!.textContent =
        project.description || 'No description provided.'
      root.querySelector<HTMLElement>('#project-owner-controls')!.hidden = team.role !== 'Owner'
      root.querySelector<HTMLElement>('#project-content')!.hidden = false
      loading!.hidden = true

      tasks.setMembers(membersResponse.members)
      search.setMembers(membersResponse.members)
      initializeProjectEditor(context, teamId, project, (updatedProject) => {
        root.querySelector<HTMLElement>('#project-name')!.textContent = updatedProject.name
        root.querySelector<HTMLElement>('#project-description')!.textContent = updatedProject.description
      })
      void search.loadLabels()
      void tasks.load()
    } catch (error) {
      if (context.onSessionExpired(error) || !context.isActive()) return
      loading!.hidden = true
      showError(pageError!, error)
    }
  }
}
