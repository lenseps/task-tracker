import { api } from '../../api/client'
import type { PageContext } from '../../app/page-context'
import { applyLabelSwatches, renderTeamLabelCards } from '../../components/renderers'
import { clearError, showError } from '../../utils/dom'
import type { LabelResponse } from '../../api/types'

export function initializeTeamLabels(context: PageContext, teamId: string): {
  load(): Promise<void>
  setOwner(isOwner: boolean): void
} {
  const root = context.root
  const section = root.querySelector<HTMLElement>('#team-labels-section')
  const list = root.querySelector<HTMLElement>('#team-label-list')
  const state = root.querySelector<HTMLElement>('#team-labels-state')
  const error = root.querySelector<HTMLElement>('#team-labels-error')
  const retry = root.querySelector<HTMLButtonElement>('#retry-team-labels')
  const toggle = root.querySelector<HTMLButtonElement>('#toggle-label-form')
  const panel = root.querySelector<HTMLElement>('#label-form-panel')
  const form = root.querySelector<HTMLFormElement>('#label-form')
  const formError = root.querySelector<HTMLElement>('#label-form-error')
  const submit = root.querySelector<HTMLButtonElement>('#label-form-submit')
  if ([section, list, state, error, retry, toggle, panel, form, formError, submit].some((e) => !e)) {
    throw new Error('The team labels template is incomplete.')
  }
  let canManage = false
  let labels: LabelResponse[] = []
  let editingLabelId: string | null = null
  let submitting = false
  const setOwner = (isOwner: boolean): void => {
    canManage = isOwner
    toggle!.hidden = !isOwner
    if (!isOwner) {
      panel!.hidden = true
      toggle!.setAttribute('aria-expanded', 'false')
    }
    if (labels.length > 0) {
      list!.innerHTML = renderTeamLabelCards(labels, canManage)
      applyLabelSwatches(list!)
    }
  }

  const load = async (): Promise<void> => {
    try {
      const response = await api.getTeamLabels(teamId)
      if (!context.isActive()) return
      labels = response.labels
      clearError(error!)
      state!.hidden = true
      retry!.hidden = true
      if (labels.length === 0) {
        list!.replaceChildren()
        list!.hidden = true
        state!.innerHTML = '<div class="empty-state"><h3>No labels yet.</h3><p>Labels help organize tasks across this team.</p></div>'
        state!.hidden = false
      } else {
        list!.hidden = false
        list!.innerHTML = renderTeamLabelCards(labels, canManage)
        applyLabelSwatches(list!)
      }
      section!.hidden = false
    } catch (loadError) {
      if (context.onSessionExpired(loadError)) return
      if (!context.isActive()) return
      state!.hidden = true
      retry!.hidden = false
      showError(error!, loadError)
      section!.hidden = false
    }
  }
  const showForm = (visible: boolean): void => {
    panel!.hidden = !visible
    toggle!.setAttribute('aria-expanded', String(visible))
    if (!visible) {
      editingLabelId = null
      form!.reset()
      root.querySelector<HTMLElement>('#label-form-title')!.textContent = 'Create a label'
      submit!.textContent = 'Create label'
      clearError(formError!)
    }
  }
  const openForm = (label: LabelResponse | null): void => {
    if (!canManage) return
    editingLabelId = label?.id ?? null
    form!.reset()
    form!.querySelector<HTMLInputElement>('input[name="name"]')!.value = label?.name ?? ''
    form!.querySelector<HTMLInputElement>('input[name="color"]')!.value = label?.color ?? ''
    root.querySelector<HTMLElement>('#label-form-title')!.textContent = label ? 'Edit label' : 'Create a label'
    submit!.textContent = label ? 'Save changes' : 'Create label'
    showForm(true)
  }

  retry!.addEventListener('click', () => void load())
  toggle!.addEventListener('click', () => {
    if (canManage) {
      if (panel!.hidden) openForm(null)
      else showForm(false)
    }
  })
  root.querySelector('#close-label-form')?.addEventListener('click', () => showForm(false))
  root.querySelector('#cancel-label-form')?.addEventListener('click', () => showForm(false))

  form!.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!canManage) return
    const values = new FormData(form!)
    const name = String(values.get('name') ?? '').trim()
    const color = String(values.get('color') ?? '').trim()
    if (submitting || !form!.reportValidity() || !name || !color) return
    if (name.length > 100 || color.length > 32) {
      showError(formError!, new Error('Label name or color exceeds the allowed length.'))
      return
    }
    submitting = true
    submit!.disabled = true
    clearError(formError!)
    const request = editingLabelId
      ? api.updateLabel(editingLabelId, name, color)
      : api.createLabel(teamId, name, color)
    void request
      .then(async () => {
        form!.reset()
        showForm(false)
        await load()
      })
      .catch((createError: unknown) => {
        if (!context.onSessionExpired(createError) && context.isActive()) showError(formError!, createError)
      })
      .finally(() => {
        submitting = false
        submit!.disabled = false
      })
  })

  list!.addEventListener('click', (event) => {
    const target = event.target
    if (!(target instanceof Element) || !canManage) return
    const button = target.closest<HTMLButtonElement>('[data-edit-label-id]')
    const label = labels.find((item) => item.id === button?.dataset.editLabelId)
    if (label) openForm(label)
  })

  return { load, setOwner }
}
