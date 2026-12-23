import { api } from '../../api/client'
import type { ProjectResponse } from '../../api/types'
import { navigate } from '../../app/navigation'
import type { PageContext } from '../../app/page-context'
import { clearError, showError } from '../../utils/dom'

export function initializeProjectEditor(
  context: PageContext,
  teamId: string,
  project: ProjectResponse,
  onUpdated: (project: ProjectResponse) => void,
): void {
  const root = context.root
  const panel = root.querySelector<HTMLElement>('#edit-project-panel')
  const toggle = root.querySelector<HTMLButtonElement>('#edit-project-toggle')
  const form = root.querySelector<HTMLFormElement>('#edit-project-form')
  const feedback = root.querySelector<HTMLElement>('#project-feedback')
  const deleteButton = root.querySelector<HTMLButtonElement>('#delete-project-button')
  if ([panel, toggle, form, feedback, deleteButton].some((item) => !item)) {
    throw new Error('The project editor template is incomplete.')
  }
  let currentProject = project

  const setVisible = (visible: boolean): void => {
    panel!.hidden = !visible
    toggle!.setAttribute('aria-expanded', String(visible))
    if (visible) panel!.querySelector<HTMLInputElement>('input[name="name"]')?.focus()
    if (!visible) clearError(feedback!)
  }
  const populate = (): void => {
    form!.querySelector<HTMLInputElement>('input[name="name"]')!.value = currentProject.name
    form!.querySelector<HTMLTextAreaElement>('textarea[name="description"]')!.value = currentProject.description
  }

  toggle!.addEventListener('click', () => {
    populate()
    setVisible(Boolean(panel!.hidden))
  })
  root.querySelector('#close-edit-project')?.addEventListener('click', () => setVisible(false))
  root.querySelector('#cancel-edit-project')?.addEventListener('click', () => setVisible(false))
  form!.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!form!.reportValidity()) return
    clearError(feedback!)
    const values = new FormData(form!)
    const name = String(values.get('name') ?? '').trim()
    const description = String(values.get('description') ?? '').trim()
    if (!name || !description) {
      showError(feedback!, new Error('Project name and description are required.'))
      return
    }
    const submit = form!.querySelector<HTMLButtonElement>('button[type="submit"]')
    if (submit) submit.disabled = true
    void api.updateProject(currentProject.id, name, description)
      .then((updatedProject) => {
        if (!context.isActive()) return
        currentProject = updatedProject
        onUpdated(updatedProject)
        setVisible(false)
        feedback!.innerHTML = '<div class="alert alert--notice" role="status">Project updated.</div>'
        feedback!.hidden = false
      })
      .catch((error: unknown) => {
        if (!context.onSessionExpired(error) && context.isActive()) showError(feedback!, error)
      })
      .finally(() => {
        if (submit) submit.disabled = false
      })
  })
  deleteButton!.addEventListener('click', () => {
    if (!window.confirm(`Delete "${currentProject.name}" and its tasks, comments, and label assignments? This cannot be undone.`)) {
      return
    }
    deleteButton!.disabled = true
    clearError(feedback!)
    void api.deleteProject(currentProject.id)
      .then(() => {
        if (context.isActive()) navigate(`/teams/${encodeURIComponent(teamId)}`)
      })
      .catch((error: unknown) => {
        if (!context.onSessionExpired(error) && context.isActive()) showError(feedback!, error)
      })
      .finally(() => {
        deleteButton!.disabled = false
      })
  })
}
