import { api } from '../../api/client'
import { navigate } from '../../app/navigation'
import type { TaskPageContext } from './context'
import { clearError, showError } from '../../utils/dom'
import { readTaskRequest, renderAssigneeOptions, toDateTimeLocal } from '../../utils/format'

export function initializeTaskEditor(context: TaskPageContext): void {
  const root = context.root
  const panel = root.querySelector<HTMLElement>('#edit-task-panel')
  const toggle = root.querySelector<HTMLButtonElement>('#edit-task-toggle')
  const form = root.querySelector<HTMLFormElement>('#edit-task-form')
  const feedback = root.querySelector<HTMLElement>('#task-feedback')
  const deleteButton = root.querySelector<HTMLButtonElement>('#delete-task-button')
  if ([panel, toggle, form, feedback, deleteButton].some((item) => !item)) {
    throw new Error('The task editor template is incomplete.')
  }

  const populate = (): void => {
    const task = context.getTask()
    if (!task) return
    form!.querySelector<HTMLInputElement>('input[name="title"]')!.value = task.title
    form!.querySelector<HTMLTextAreaElement>('textarea[name="description"]')!.value = task.description
    form!.querySelector<HTMLSelectElement>('select[name="status"]')!.value = task.status
    form!.querySelector<HTMLInputElement>('input[name="dueDate"]')!.value = toDateTimeLocal(task.dueDate)
    form!.querySelector<HTMLSelectElement>('select[name="assigneeId"]')!.innerHTML =
      renderAssigneeOptions(context.getMembers(), task.assigneeId)
  }
  const setVisible = (visible: boolean): void => {
    panel!.hidden = !visible
    toggle!.setAttribute('aria-expanded', String(visible))
    if (visible) panel!.querySelector<HTMLInputElement>('input[name="title"]')?.focus()
    if (!visible) clearError(feedback!)
  }

  toggle!.addEventListener('click', () => {
    populate()
    setVisible(Boolean(panel!.hidden))
  })
  root.querySelector('#close-edit-task')?.addEventListener('click', () => setVisible(false))
  root.querySelector('#cancel-edit-task')?.addEventListener('click', () => setVisible(false))
  form!.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!context.getTask() || !form!.reportValidity()) return
    clearError(feedback!)
    const request = readTaskRequest(new FormData(form!), feedback!)
    if (!request) return
    const submit = form!.querySelector<HTMLButtonElement>('button[type="submit"]')
    if (submit) submit.disabled = true
    void api.updateTask(context.taskId, request)
      .then(async (updatedTask) => {
        if (!context.isActive()) return
        context.updateTaskView(updatedTask)
        setVisible(false)
        await context.refreshTaskDetails()
        feedback!.innerHTML = '<div class="alert alert--notice" role="status">Task updated.</div>'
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
    const task = context.getTask()
    if (!task || !window.confirm(`Delete "${task.title}"? This action cannot be undone.`)) return
    deleteButton!.disabled = true
    clearError(feedback!)
    void api.deleteTask(context.taskId)
      .then(() => {
        if (context.isActive()) {
          navigate(`/teams/${encodeURIComponent(context.teamId)}/projects/${encodeURIComponent(context.projectId)}`)
        }
      })
      .catch((error: unknown) => {
        if (!context.onSessionExpired(error) && context.isActive()) showError(feedback!, error)
      })
      .finally(() => {
        deleteButton!.disabled = false
      })
  })
}
