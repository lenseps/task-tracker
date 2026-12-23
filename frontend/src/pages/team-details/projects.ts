import { api } from '../../api/client'
import type { PageContext } from '../../app/page-context'
import { renderProjectCards } from '../../components/renderers'
import { clearError, showError } from '../../utils/dom'

export function initializeTeamProjects(context: PageContext, teamId: string): {
  load(): Promise<void>
  setOwner(isOwner: boolean): void
} {
  const root = context.root
  const section = root.querySelector<HTMLElement>('#team-projects-section')
  const list = root.querySelector<HTMLElement>('#project-grid')
  const state = root.querySelector<HTMLElement>('#projects-state')
  const error = root.querySelector<HTMLElement>('#projects-error')
  const toggle = root.querySelector<HTMLButtonElement>('#toggle-project-form')
  const panel = root.querySelector<HTMLElement>('#create-project-panel')
  const form = root.querySelector<HTMLFormElement>('#create-project-form')
  const submit = form?.querySelector<HTMLButtonElement>('button[type="submit"]')
  const formError = root.querySelector<HTMLElement>('#create-project-error')
  const required = [section, list, state, error, toggle, panel, form, submit, formError]
  if (required.some((element) => !element)) throw new Error('The team projects template is incomplete.')
  let isOwner = false
  const setOwner = (value: boolean): void => {
    isOwner = value
    toggle!.hidden = !value
    if (!value) {
      panel!.hidden = true
      toggle!.setAttribute('aria-expanded', 'false')
    }
  }

  const load = async (): Promise<void> => {
    try {
      const response = await api.getTeamProjects(teamId)
      if (!context.isActive()) return
      clearError(error!)
      state!.hidden = true
      list!.hidden = false
      list!.innerHTML = renderProjectCards(teamId, response.projects)
      section!.hidden = false
    } catch (loadError) {
      if (context.onSessionExpired(loadError)) return
      if (!context.isActive()) return
      state!.hidden = true
      showError(error!, loadError)
      section!.hidden = false
    }
  }

  const showForm = (visible: boolean): void => {
    panel!.hidden = !visible
    toggle!.setAttribute('aria-expanded', String(visible))
    if (visible) panel!.scrollIntoView({ behavior: 'smooth', block: 'nearest' })
  }

  toggle!.addEventListener('click', () => {
    if (isOwner) showForm(Boolean(panel!.hidden))
  })
  root.querySelector('#close-project-form')?.addEventListener('click', () => showForm(false))
  root.querySelector('#cancel-project-form')?.addEventListener('click', () => showForm(false))

  form!.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!isOwner) return
    const values = new FormData(form!)
    const name = String(values.get('name') ?? '').trim()
    const description = String(values.get('description') ?? '').trim()
    if (!name || !description || !form!.reportValidity()) return
    submit!.disabled = true
    clearError(formError!)
    void api.createProject(teamId, name, description)
      .then(async () => {
        form!.reset()
        showForm(false)
        await load()
      })
      .catch((createError: unknown) => {
        if (!context.onSessionExpired(createError) && context.isActive()) {
          showError(formError!, createError)
        }
      })
      .finally(() => {
        submit!.disabled = false
      })
  })

  return { load, setOwner }
}
