import { ApiError, api } from '../../api/client'
import type { LabelResponse } from '../../api/types'
import type { TaskPageContext } from './context'
import { applyLabelSwatches, renderAssignableLabelOptions, renderTaskLabelCards } from '../../components/renderers'
import { clearError, showError } from '../../utils/dom'

export function initializeTaskLabels(context: TaskPageContext): {
  load(): Promise<void>
} {
  const root = context.root
  const panel = root.querySelector<HTMLElement>('#task-labels-content')
  const list = root.querySelector<HTMLUListElement>('#task-label-list')
  const state = root.querySelector<HTMLElement>('#task-labels-state')
  const error = root.querySelector<HTMLElement>('#task-labels-error')
  const feedback = root.querySelector<HTMLElement>('#task-label-feedback')
  const form = root.querySelector<HTMLFormElement>('#assign-task-label-form')
  const retry = root.querySelector<HTMLButtonElement>('#retry-task-labels')
  const select = form?.querySelector<HTMLSelectElement>('select[name="labelId"]')
  const submit = root.querySelector<HTMLButtonElement>('#assign-task-label-button')
  if ([panel, list, state, error, feedback, form, retry, select, submit].some((item) => !item)) {
    throw new Error('The task labels template is incomplete.')
  }

  let assigned: LabelResponse[] = []
  let teamLabels: LabelResponse[] = []
  let mutationPending = false
  let loadVersion = 0

  const updateControls = (): void => {
    const hasAvailable = teamLabels.some((label) =>
      !assigned.some((item) => item.id.toLowerCase() === label.id.toLowerCase()),
    )
    select!.disabled = mutationPending || !hasAvailable
    submit!.disabled = mutationPending || !hasAvailable
    list!.querySelectorAll<HTMLButtonElement>('[data-remove-task-label]').forEach((button) => {
      button.disabled = mutationPending
    })
  }
  const render = (): void => {
    list!.innerHTML = renderTaskLabelCards(assigned)
    applyLabelSwatches(list!)
    select!.innerHTML = renderAssignableLabelOptions(teamLabels, assigned)
    panel!.hidden = false
    state!.hidden = true
    updateControls()
  }
  const load = async (): Promise<void> => {
    const currentLoad = ++loadVersion
    state!.hidden = false
    state!.innerHTML = '<span class="loading-dot"></span> Loading labels…'
    panel!.hidden = true
    clearError(error!)
    retry!.hidden = true
    try {
      const [assignedResponse, teamResponse] = await Promise.all([
        api.getTaskLabels(context.taskId),
        api.getTeamLabels(context.teamId),
      ])
      if (!context.isActive() || currentLoad !== loadVersion) return
      assigned = assignedResponse.labels
      teamLabels = teamResponse.labels
      render()
    } catch (loadError) {
      if (context.onSessionExpired(loadError) || !context.isActive() || currentLoad !== loadVersion) return
      state!.hidden = true
      showError(error!, loadError)
      retry!.hidden = false
    }
  }

  retry!.addEventListener('click', () => void load())
  form!.addEventListener('submit', (event) => {
    event.preventDefault()
    if (mutationPending || !form!.reportValidity()) return
    clearError(feedback!)
    const labelId = String(new FormData(form!).get('labelId') ?? '')
    if (!teamLabels.some((label) => label.id.toLowerCase() === labelId.toLowerCase())) {
      showError(feedback!, new Error('Choose a label from this team.'))
      return
    }
    mutationPending = true
    form!.setAttribute('aria-busy', 'true')
    updateControls()
    void api.assignTaskLabel(context.taskId, labelId)
      .then(async () => {
        if (!context.isActive()) return
        form!.reset()
        await load()
      })
      .catch(async (assignError: unknown) => {
        if (context.onSessionExpired(assignError) || !context.isActive()) return
        if (assignError instanceof ApiError && assignError.status === 409) {
          showError(feedback!, new Error('This label is already assigned to the task. The assigned labels were refreshed.'))
          await load()
          return
        }
        showError(feedback!, assignError)
      })
      .finally(() => {
        mutationPending = false
        form!.removeAttribute('aria-busy')
        updateControls()
      })
  })
  list!.addEventListener('click', (event) => {
    if (mutationPending || !(event.target instanceof Element)) return
    const button = event.target.closest<HTMLButtonElement>('[data-remove-task-label]')
    const label = assigned.find((item) => item.id.toLowerCase() === button?.dataset.removeTaskLabel?.toLowerCase())
    if (!button || !label || !window.confirm(`Remove "${label.name}" from this task?`)) return
    clearError(feedback!)
    mutationPending = true
    updateControls()
    void api.removeTaskLabel(context.taskId, label.id)
      .then(async () => {
        if (context.isActive()) await load()
      })
      .catch((removeError: unknown) => {
        if (!context.onSessionExpired(removeError) && context.isActive()) showError(feedback!, removeError)
      })
      .finally(() => {
        mutationPending = false
        updateControls()
      })
  })

  return { load }
}
