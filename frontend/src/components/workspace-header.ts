import headerTemplate from '../templates/components/workspace-header.html?raw'
import type { UserResponse } from '../api/types'
import { initials } from '../utils/format'
import { mountTemplate } from '../utils/template'

export function mountWorkspaceHeader(root: ParentNode, user: UserResponse): void {
  mountTemplate(root, '[data-workspace-header]', headerTemplate)
  const header = root.querySelector<HTMLElement>('.topbar')
  const avatar = header?.querySelector<HTMLElement>('#account-avatar')
  const name = header?.querySelector<HTMLElement>('#account-name')
  if (!header || !avatar || !name) {
    throw new Error('The workspace header template is incomplete.')
  }

  avatar.textContent = initials(user.userName || user.email)
  name.textContent = user.userName
}
