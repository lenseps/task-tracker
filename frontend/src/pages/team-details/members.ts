import { api } from '../../api/client'
import type { TeamMemberResponse } from '../../api/types'
import type { PageContext } from '../../app/page-context'
import { renderMemberList } from '../../components/renderers'
import { clearError, showError } from '../../utils/dom'

export interface TeamMembersController {
  load(): Promise<TeamMemberResponse[]>
}

export function initializeTeamMembers(
  context: PageContext,
  teamId: string,
  onLoaded: (members: TeamMemberResponse[]) => void,
): TeamMembersController {
  const root = context.root
  const section = root.querySelector<HTMLElement>('#team-members-section')
  const list = root.querySelector<HTMLElement>('#team-members-list')
  const count = root.querySelector<HTMLElement>('#member-count')
  const error = root.querySelector<HTMLElement>('#members-error')
  const formError = root.querySelector<HTMLElement>('#add-member-error')
  const panel = root.querySelector<HTMLElement>('#add-member-panel')
  const form = root.querySelector<HTMLFormElement>('#add-member-form')
  const submit = form?.querySelector<HTMLButtonElement>('button[type="submit"]')
  const required = [section, list, count, error, formError, panel, form, submit]
  if (required.some((element) => !element)) {
    throw new Error('The team members template is incomplete.')
  }
  let members: TeamMemberResponse[] = []
  let canManage = false

  const render = (): void => {
    if (!context.isActive()) return
    section!.hidden = false
    count!.textContent = `${members.length} ${members.length === 1 ? 'person' : 'people'} in this team`
    panel!.hidden = !canManage
    list!.innerHTML = renderMemberList(members, canManage, context.user.id)
    onLoaded(members)
  }

  const load = async (): Promise<TeamMemberResponse[]> => {
    try {
      const response = await api.getTeamMembers(teamId)
      if (!context.isActive()) return members
      members = response.members
      canManage = members.some(
        (member) => member.userId.toLowerCase() === context.user.id.toLowerCase() && member.role === 'Owner',
      )
      clearError(error!)
      render()
      return members
    } catch (loadError) {
      if (context.onSessionExpired(loadError)) return members
      if (context.isActive()) {
        section!.hidden = false
        showError(error!, loadError)
      }
      return members
    }
  }

  const removeMember = async (userId: string): Promise<void> => {
    try {
      await api.removeTeamMember(teamId, userId)
      await load()
    } catch (removeError) {
      if (!context.onSessionExpired(removeError) && context.isActive()) {
        showError(error!, removeError)
      }
    }
  }

  list!.addEventListener('click', (event) => {
    const target = event.target
    if (!(target instanceof Element)) return
    const button = target.closest<HTMLButtonElement>('[data-remove-member]')
    if (!button || !canManage) return
    const userId = button.dataset.removeMember
    if (userId) void removeMember(userId)
  })

  form!.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!canManage) return
    const email = String(new FormData(form!).get('email') ?? '').trim()
    if (!email) return
    submit!.disabled = true
    clearError(formError!)
    void api.addTeamMember(teamId, email)
      .then(async () => {
        form!.reset()
        await load()
      })
      .catch((addError: unknown) => {
        if (!context.onSessionExpired(addError) && context.isActive()) showError(formError!, addError)
      })
      .finally(() => {
        submit!.disabled = false
      })
  })

  return {
    load,
  }
}
