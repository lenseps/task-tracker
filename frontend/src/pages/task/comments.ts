import { api } from '../../api/client'
import type { TaskPageContext } from './context'
import { renderCommentList } from '../../components/renderers'
import { clearError, showError } from '../../utils/dom'

export function initializeTaskComments(context: TaskPageContext): {
  load(): Promise<void>
} {
  const root = context.root
  const form = root.querySelector<HTMLFormElement>('#create-comment-form')
  const feedback = root.querySelector<HTMLElement>('#comment-feedback')
  const list = root.querySelector<HTMLOListElement>('#comment-list')
  const state = root.querySelector<HTMLElement>('#comments-state')
  const error = root.querySelector<HTMLElement>('#comments-error')
  const retry = root.querySelector<HTMLButtonElement>('#retry-comments')
  const submit = form?.querySelector<HTMLButtonElement>('button[type="submit"]')
  const content = form?.querySelector<HTMLTextAreaElement>('textarea[name="content"]')
  if ([form, feedback, list, state, error, retry, submit, content].some((item) => !item)) {
    throw new Error('The task comments template is incomplete.')
  }
  let submitting = false
  let loadVersion = 0

  const load = async (): Promise<void> => {
    const currentLoad = ++loadVersion
    state!.hidden = false
    state!.innerHTML = '<span class="loading-dot"></span> Loading comments…'
    list!.hidden = true
    list!.replaceChildren()
    clearError(error!)
    retry!.hidden = true
    try {
      const response = await api.getTaskComments(context.taskId)
      if (!context.isActive() || currentLoad !== loadVersion) return
      if (response.comments.length === 0) {
        state!.innerHTML = '<div class="empty-state"><h3>No comments yet.</h3><p>Start the conversation with your team.</p></div>'
        state!.hidden = false
        return
      }
      state!.hidden = true
      list!.innerHTML = renderCommentList(response.comments, context.getMembers(), context.user.id)
      list!.hidden = false
    } catch (loadError) {
      if (context.onSessionExpired(loadError) || !context.isActive() || currentLoad !== loadVersion) return
      state!.hidden = true
      showError(error!, loadError)
      retry!.hidden = false
    }
  }

  form!.addEventListener('submit', (event) => {
    event.preventDefault()
    if (submitting || !form!.reportValidity()) return
    clearError(feedback!)
    const comment = String(new FormData(form!).get('content') ?? '').trim()
    if (!comment) {
      showError(feedback!, new Error('Comment content is required.'))
      return
    }
    if (comment.length > 4000) {
      showError(feedback!, new Error('Comments must be 4,000 characters or fewer.'))
      return
    }
    submitting = true
    form!.setAttribute('aria-busy', 'true')
    submit!.disabled = true
    content!.disabled = true
    void api.createComment(context.taskId, comment)
      .then(async () => {
        if (!context.isActive()) return
        form!.reset()
        await load()
      })
      .catch((createError: unknown) => {
        if (!context.onSessionExpired(createError) && context.isActive()) showError(feedback!, createError)
      })
      .finally(() => {
        submitting = false
        form!.removeAttribute('aria-busy')
        submit!.disabled = false
        content!.disabled = false
      })
  })

  retry!.addEventListener('click', () => void load())
  list!.addEventListener('click', (event) => {
    if (!(event.target instanceof Element)) return
    const button = event.target.closest<HTMLButtonElement>('[data-comment-id]')
    const commentId = button?.dataset.commentId
    if (!button || !commentId || !window.confirm('Delete this comment? This action cannot be undone.')) return
    button.disabled = true
    clearError(feedback!)
    void api.deleteComment(commentId)
      .then(async () => {
        if (context.isActive()) await load()
      })
      .catch((deleteError: unknown) => {
        if (!context.onSessionExpired(deleteError) && context.isActive()) showError(feedback!, deleteError)
      })
      .finally(() => {
        button.disabled = false
      })
  })

  return { load }
}
