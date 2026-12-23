import { api } from '../api/client'
import type { TeamMemberResponse } from '../api/types'
import { bindLogout } from '../app/actions'
import type { PageContext } from '../app/page-context'
import { mountWorkspaceHeader } from '../components/workspace-header'
import { showError } from '../utils/dom'
import { renderTemplate, mountTemplate } from '../utils/template'
import pageTemplate from '../templates/team-details/page.html?raw'
import membersTemplate from '../templates/team-details/members.html?raw'
import projectsTemplate from '../templates/team-details/projects.html?raw'
import labelsTemplate from '../templates/team-details/labels.html?raw'
import { initializeTeamLabels } from './team-details/labels'
import { initializeTeamMembers } from './team-details/members'
import { initializeTeamProjects } from './team-details/projects'

export function renderTeamDetails(teamId: string, context: PageContext): void {
  const { root } = context
  root.innerHTML = renderTemplate(pageTemplate, {})
  mountWorkspaceHeader(root, context.user)
  mountTemplate(root, '[data-template="team-members-section"]', membersTemplate)
  mountTemplate(root, '[data-template="team-projects-section"]', projectsTemplate)
  mountTemplate(root, '[data-template="team-labels-section"]', labelsTemplate)
  bindLogout(context, '#team-page-error')

  const state = root.querySelector<HTMLElement>('#team-details-state')
  const pageError = root.querySelector<HTMLElement>('#team-page-error')
  const content = root.querySelector<HTMLElement>('#team-details-content')
  if (!state || !pageError || !content) throw new Error('The team details template is incomplete.')

  const projects = initializeTeamProjects(context, teamId)
  const labels = initializeTeamLabels(context, teamId)
  const members = initializeTeamMembers(context, teamId, (loadedMembers: TeamMemberResponse[]) => {
    const role = loadedMembers.find((member) => member.userId.toLowerCase() === context.user.id.toLowerCase())?.role
    const roleElement = root.querySelector<HTMLElement>('#current-team-role')!
    roleElement.innerHTML = role
      ? `<span class="role-badge role-badge--${role === 'Owner' ? 'owner' : 'member'}">${role}</span>`
      : 'Unavailable'
    projects.setOwner(role === 'Owner')
    labels.setOwner(role === 'Owner')
  })
  void members.load()

  void api.getTeam(teamId)
    .then(async (team) => {
      if (!context.isActive()) return
      root.querySelector<HTMLElement>('#team-name')!.textContent = team.name
      root.querySelector<HTMLElement>('#team-description')!.textContent = team.description
      content.hidden = false
      state.hidden = true
      await Promise.all([projects.load(), labels.load()])
    })
    .catch((error: unknown) => {
      if (context.onSessionExpired(error) || !context.isActive()) return
      state.hidden = true
      showError(pageError, error)
    })
}
