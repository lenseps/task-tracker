import { api, ApiError } from '../api/client'
import type { LabelResponse, ProjectResponse, TaskResponse, TeamMemberResponse } from '../api/types'
import { app } from '../app/root'
import { navigate } from '../app/navigation'
import { appState } from '../app/state'
import { clearError, escapeHtml, showError } from '../utils/dom'
import { redirectForExpiredSession } from '../utils/session'
import { formatDate, formatTimestamp, memberDisplayName, readTaskRequest, renderAssigneeOptions, toDateTimeLocal, formatTaskStatus } from '../utils/format'
import { applyLabelSwatches, renderAssignableLabelOptions, renderCommentList, renderTaskLabelCards } from '../components/renderers'
import { renderWorkspaceHeader } from '../components/workspace-header'

export function renderTaskDetails(teamId: string, projectId: string, taskId: string, version: number): void {
  app.innerHTML = `
    <div class="app-shell">
${renderWorkspaceHeader()}
      <main class="workspace">
        <a class="back-link" href="/teams/${encodeURIComponent(teamId)}/projects/${encodeURIComponent(projectId)}" data-route>
          <span aria-hidden="true">←</span> Back to project
        </a>
        <div id="task-page-error" hidden></div>
        <div id="task-loading" class="team-page-state" role="status" aria-live="polite">
          <span class="loading-dot"></span> Loading task…
        </div>
        <article id="task-content" hidden>
          <header class="task-details-header">
            <div>
              <span class="eyebrow" id="task-project-name"></span>
              <h1 id="task-title"></h1>
              <p id="task-description"></p>
            </div>
            <div class="task-actions" id="task-controls" hidden>
              <span id="task-status"></span>
              <button class="button button--quiet" id="edit-task-toggle" type="button" aria-expanded="false">
                Edit task
              </button>
              <button class="button button--danger" id="delete-task-button" type="button">Delete task</button>
            </div>
          </header>
          <div class="task-details-grid">
            <div><dt>Assignee</dt><dd id="task-assignee"></dd></div>
            <div><dt>Author</dt><dd id="task-author"></dd></div>
            <div><dt>Due date</dt><dd id="task-due-date"></dd></div>
            <div><dt>Created</dt><dd id="task-created-at"></dd></div>
            <div><dt>Last updated</dt><dd id="task-updated-at"></dd></div>
          </div>
          <div id="task-feedback" hidden></div>
          <section class="edit-task-panel" id="edit-task-panel" hidden aria-labelledby="edit-task-heading">
            <div class="panel-heading">
              <div>
                <span class="eyebrow">Team task</span>
                <h2 id="edit-task-heading">Edit task</h2>
              </div>
              <button class="icon-button" id="close-edit-task" type="button" aria-label="Close task editor">×</button>
            </div>
            <form id="edit-task-form" class="task-form">
              <label class="field">
                <span>Title</span>
                <input name="title" type="text" maxlength="200" required />
              </label>
              <label class="field">
                <span>Description</span>
                <textarea name="description" rows="3" maxlength="5000" required></textarea>
              </label>
              <div class="task-form__options">
                <label class="field">
                  <span>Status</span>
                  <select name="status" required>
                    <option value="ToDo">To do</option>
                    <option value="InProgress">In progress</option>
                    <option value="InReview">In review</option>
                    <option value="Done">Done</option>
                  </select>
                </label>
                <label class="field">
                  <span>Due date</span>
                  <input name="dueDate" type="datetime-local" />
                </label>
                <label class="field">
                  <span>Assignee</span>
                  <select name="assigneeId"></select>
                </label>
              </div>
              <div class="form-actions">
                <button class="button button--quiet" id="cancel-edit-task" type="button">Cancel</button>
                <button class="button button--primary" type="submit">Save changes</button>
              </div>
            </form>
          </section>
          <section class="task-labels-section" aria-labelledby="task-labels-title">
            <div class="section-heading">
              <div>
                <h2 id="task-labels-title">Labels</h2>
                <p>Labels assigned to this task.</p>
              </div>
            </div>
            <div id="task-label-feedback" hidden></div>
            <div id="task-labels-error" hidden></div>
            <button class="button button--quiet button--small" id="retry-task-labels" type="button" hidden>
              Retry loading labels
            </button>
            <div id="task-labels-state" class="team-state" role="status" aria-live="polite">
              <span class="loading-dot"></span> Loading labels…
            </div>
            <div id="task-labels-content" hidden>
              <ul id="task-label-list" class="task-label-list" aria-label="Assigned task labels"></ul>
              <form id="assign-task-label-form" class="assign-label-form">
                <label class="field">
                  <span>Assign a team label</span>
                  <select name="labelId" required></select>
                </label>
                <button class="button button--primary" id="assign-task-label-button" type="submit">Assign label</button>
              </form>
            </div>
          </section>
          <section class="comments-section" aria-labelledby="comments-title">
            <div class="section-heading comments-section__heading">
              <div>
                <h2 id="comments-title">Comments</h2>
                <p>Conversation about this task.</p>
              </div>
            </div>
            <div id="comment-feedback" hidden></div>
            <form id="create-comment-form" class="comment-form">
              <label class="field">
                <span>Write a comment</span>
                <textarea
                  name="content"
                  rows="4"
                  maxlength="4000"
                  placeholder="Share an update or ask a question…"
                  required
                ></textarea>
              </label>
              <div class="comment-form__actions">
                <span>Up to 4,000 characters</span>
                <button class="button button--primary" type="submit">Add comment</button>
              </div>
            </form>
            <div id="comments-error" hidden></div>
            <button class="button button--quiet button--small" id="retry-comments" type="button" hidden>
              Retry loading comments
            </button>
            <div id="comments-state" class="team-state" role="status" aria-live="polite">
              <span class="loading-dot"></span> Loading comments…
            </div>
            <ol id="comment-list" class="comment-list" aria-label="Comments on this task" hidden></ol>
          </section>
        </article>
      </main>
    </div>
  `

  app.querySelector<HTMLButtonElement>('#logout-button')?.addEventListener('click', (event) => {
    const button = event.currentTarget
    const pageError = app.querySelector<HTMLElement>('#task-page-error')
    if (!(button instanceof HTMLButtonElement) || !pageError) return
    button.disabled = true
    clearError(pageError)
    void api.logout()
      .then(() => {
        appState.currentUser = null
        appState.authNotice = null
        navigate('/login', true)
      })
      .catch((error: unknown) => {
        if (!redirectForExpiredSession(error)) showError(pageError, error)
      })
      .finally(() => {
        if (button.isConnected) button.disabled = false
      })
  })

  let project: ProjectResponse | null = null
  let task: TaskResponse | null = null
  let teamMembers: TeamMemberResponse[] = []
  const editPanel = app.querySelector<HTMLElement>('#edit-task-panel')
  const editToggle = app.querySelector<HTMLButtonElement>('#edit-task-toggle')
  const editForm = app.querySelector<HTMLFormElement>('#edit-task-form')
  const feedback = app.querySelector<HTMLElement>('#task-feedback')
  const commentForm = app.querySelector<HTMLFormElement>('#create-comment-form')
  const commentFeedback = app.querySelector<HTMLElement>('#comment-feedback')
  const commentList = app.querySelector<HTMLOListElement>('#comment-list')
  const commentsState = app.querySelector<HTMLElement>('#comments-state')
  const commentsError = app.querySelector<HTMLElement>('#comments-error')
  const retryCommentsButton = app.querySelector<HTMLButtonElement>('#retry-comments')
  const taskLabelContent = app.querySelector<HTMLElement>('#task-labels-content')
  const taskLabelList = app.querySelector<HTMLUListElement>('#task-label-list')
  const taskLabelsState = app.querySelector<HTMLElement>('#task-labels-state')
  const taskLabelsError = app.querySelector<HTMLElement>('#task-labels-error')
  const taskLabelFeedback = app.querySelector<HTMLElement>('#task-label-feedback')
  const taskLabelForm = app.querySelector<HTMLFormElement>('#assign-task-label-form')
  const retryTaskLabelsButton = app.querySelector<HTMLButtonElement>('#retry-task-labels')
  let teamLabels: LabelResponse[] = []
  let assignedTaskLabels: LabelResponse[] = []
  let taskLabelMutationPending = false
  let commentSubmitting = false

  const updateTaskLabelControls = (): void => {
    const select = taskLabelForm?.querySelector<HTMLSelectElement>('select[name="labelId"]')
    const submitButton = app.querySelector<HTMLButtonElement>('#assign-task-label-button')
    const hasAvailableLabels = teamLabels.some((label) =>
      !assignedTaskLabels.some((assigned) => assigned.id.toLowerCase() === label.id.toLowerCase()),
    )
    if (select) select.disabled = taskLabelMutationPending || !hasAvailableLabels
    if (submitButton) submitButton.disabled = taskLabelMutationPending || !hasAvailableLabels
    taskLabelList?.querySelectorAll<HTMLButtonElement>('[data-remove-task-label]').forEach((button) => {
      button.disabled = taskLabelMutationPending
    })
  }

  const renderAssignedTaskLabels = (): void => {
    if (!taskLabelList || !taskLabelContent || !taskLabelsState) return
    taskLabelList.innerHTML = renderTaskLabelCards(assignedTaskLabels)
    applyLabelSwatches(taskLabelList)
    const select = taskLabelForm?.querySelector<HTMLSelectElement>('select[name="labelId"]')
    if (select) select.innerHTML = renderAssignableLabelOptions(teamLabels, assignedTaskLabels)
    taskLabelContent.hidden = false
    taskLabelsState.hidden = true
    updateTaskLabelControls()
  }

  async function loadTaskLabels(): Promise<void> {
    if (!taskLabelContent || !taskLabelList || !taskLabelsState || !taskLabelsError || !retryTaskLabelsButton) return
    taskLabelsState.hidden = false
    taskLabelsState.innerHTML = '<span class="loading-dot"></span> Loading labels…'
    taskLabelContent.hidden = true
    clearError(taskLabelsError)
    retryTaskLabelsButton.hidden = true
    try {
      const [assignedResponse, teamResponse] = await Promise.all([
        api.getTaskLabels(taskId),
        api.getTeamLabels(teamId),
      ])
      if (version !== appState.renderVersion || !taskLabelsState.isConnected) return
      assignedTaskLabels = assignedResponse.labels
      teamLabels = teamResponse.labels
      renderAssignedTaskLabels()
    } catch (error) {
      if (version !== appState.renderVersion) return
      if (redirectForExpiredSession(error)) return
      taskLabelsState.hidden = true
      showError(taskLabelsError, error)
      retryTaskLabelsButton.hidden = false
    }
  }

  retryTaskLabelsButton?.addEventListener('click', () => {
    void loadTaskLabels()
  })

  taskLabelForm?.addEventListener('submit', (event) => {
    event.preventDefault()
    if (taskLabelMutationPending || !taskLabelForm.reportValidity() || !taskLabelFeedback) return
    clearError(taskLabelFeedback)
    const labelId = String(new FormData(taskLabelForm).get('labelId') ?? '')
    if (!teamLabels.some((label) => label.id.toLowerCase() === labelId.toLowerCase())) {
      showError(taskLabelFeedback, new Error('Choose a label from this team.'))
      return
    }

    taskLabelMutationPending = true
    taskLabelForm.setAttribute('aria-busy', 'true')
    updateTaskLabelControls()
    void api.assignTaskLabel(taskId, labelId)
      .then(async () => {
        if (version !== appState.renderVersion) return
        taskLabelForm.reset()
        await loadTaskLabels()
      })
      .catch(async (error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version !== appState.renderVersion || !taskLabelFeedback.isConnected) return
        if (error instanceof ApiError && error.status === 409) {
          showError(taskLabelFeedback, new Error('This label is already assigned to the task. The assigned labels were refreshed.'))
          await loadTaskLabels()
          return
        }
        showError(taskLabelFeedback, error)
      })
      .finally(() => {
        taskLabelMutationPending = false
        if (taskLabelForm.isConnected) taskLabelForm.removeAttribute('aria-busy')
        updateTaskLabelControls()
      })
  })

  taskLabelList?.addEventListener('click', (event) => {
    if (taskLabelMutationPending || !(event.target instanceof Element) || !taskLabelFeedback) return
    const button = event.target.closest<HTMLButtonElement>('[data-remove-task-label]')
    const labelId = button?.dataset.removeTaskLabel
    const label = assignedTaskLabels.find((item) => item.id.toLowerCase() === labelId?.toLowerCase())
    if (!button || !label) return
    if (!window.confirm(`Remove "${label.name}" from this task?`)) return

    clearError(taskLabelFeedback)
    taskLabelMutationPending = true
    updateTaskLabelControls()
    void api.removeTaskLabel(taskId, label.id)
      .then(async () => {
        if (version === appState.renderVersion) await loadTaskLabels()
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === appState.renderVersion && taskLabelFeedback.isConnected) showError(taskLabelFeedback, error)
      })
      .finally(() => {
        taskLabelMutationPending = false
        updateTaskLabelControls()
      })
  })

  commentForm?.addEventListener('submit', (event) => {
    event.preventDefault()
    if (commentSubmitting || !commentForm.reportValidity() || !commentFeedback) return
    clearError(commentFeedback)
    const content = String(new FormData(commentForm).get('content') ?? '').trim()
    if (!content) {
      showError(commentFeedback, new Error('Comment content is required.'))
      return
    }
    if (content.length > 4000) {
      showError(commentFeedback, new Error('Comments must be 4,000 characters or fewer.'))
      return
    }

    const submitButton = commentForm.querySelector<HTMLButtonElement>('button[type="submit"]')
    const contentInput = commentForm.querySelector<HTMLTextAreaElement>('textarea[name="content"]')
    commentSubmitting = true
    commentForm.setAttribute('aria-busy', 'true')
    if (submitButton) submitButton.disabled = true
    if (contentInput) contentInput.disabled = true

    void api.createComment(taskId, content)
      .then(async () => {
        if (version !== appState.renderVersion) return
        commentForm.reset()
        await loadComments()
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === appState.renderVersion && commentFeedback.isConnected) showError(commentFeedback, error)
      })
      .finally(() => {
        commentSubmitting = false
        if (commentForm.isConnected) commentForm.removeAttribute('aria-busy')
        if (submitButton?.isConnected) submitButton.disabled = false
        if (contentInput?.isConnected) contentInput.disabled = false
      })
  })

  retryCommentsButton?.addEventListener('click', () => {
    void loadComments()
  })

  commentList?.addEventListener('click', (event) => {
    if (!(event.target instanceof Element)) return
    const button = event.target.closest<HTMLButtonElement>('button[data-comment-id]')
    const commentId = button?.dataset.commentId
    if (!button || !commentId || !commentFeedback) return
    if (!window.confirm('Delete this comment? This action cannot be undone.')) return

    button.disabled = true
    clearError(commentFeedback)
    void api.deleteComment(commentId)
      .then(async () => {
        if (version === appState.renderVersion) await loadComments()
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === appState.renderVersion && commentFeedback.isConnected) showError(commentFeedback, error)
      })
      .finally(() => {
        if (button.isConnected) button.disabled = false
      })
  })

  const setEditFormVisible = (visible: boolean): void => {
    if (!editPanel || !editToggle) return
    editPanel.hidden = !visible
    editToggle.setAttribute('aria-expanded', String(visible))
    if (visible) editPanel.querySelector<HTMLInputElement>('input[name="title"]')?.focus()
    if (!visible && feedback) clearError(feedback)
  }

  editToggle?.addEventListener('click', () => {
    if (task) populateTaskForm(task)
    setEditFormVisible(Boolean(editPanel?.hidden))
  })
  app.querySelector<HTMLButtonElement>('#close-edit-task')?.addEventListener('click', () => {
    setEditFormVisible(false)
  })
  app.querySelector<HTMLButtonElement>('#cancel-edit-task')?.addEventListener('click', () => {
    setEditFormVisible(false)
  })

  editForm?.addEventListener('submit', (event) => {
    event.preventDefault()
    if (!task || !editForm.reportValidity() || !feedback) return
    clearError(feedback)
    const values = new FormData(editForm)
    const request = readTaskRequest(values, feedback)
    if (!request) return

    const submitButton = editForm.querySelector<HTMLButtonElement>('button[type="submit"]')
    if (submitButton) submitButton.disabled = true
    void api.updateTask(taskId, request)
      .then(async (updatedTask) => {
        if (version !== appState.renderVersion) return
        task = updatedTask
        updateTaskView(updatedTask)
        setEditFormVisible(false)
        await refreshTaskDetails()
        if (feedback) {
          feedback.innerHTML = '<div class="alert alert--notice" role="status">Task updated.</div>'
          feedback.hidden = false
        }
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === appState.renderVersion && feedback?.isConnected) showError(feedback, error)
      })
      .finally(() => {
        if (submitButton?.isConnected) submitButton.disabled = false
      })
  })

  app.querySelector<HTMLButtonElement>('#delete-task-button')?.addEventListener('click', (event) => {
    const button = event.currentTarget
    if (!(button instanceof HTMLButtonElement) || !task) return
    if (!window.confirm(`Delete "${task.title}"? This action cannot be undone.`)) return

    button.disabled = true
    if (feedback) clearError(feedback)
    void api.deleteTask(taskId)
      .then(() => {
        if (version === appState.renderVersion) {
          navigate(`/teams/${encodeURIComponent(teamId)}/projects/${encodeURIComponent(projectId)}`)
        }
      })
      .catch((error: unknown) => {
        if (redirectForExpiredSession(error)) return
        if (version === appState.renderVersion && feedback?.isConnected) showError(feedback, error)
      })
      .finally(() => {
        if (button.isConnected) button.disabled = false
      })
  })

  void loadTask()

  async function loadComments(): Promise<void> {
    if (!commentsState || !commentList || !commentsError || !retryCommentsButton) return

    commentsState.hidden = false
    commentsState.innerHTML = '<span class="loading-dot"></span> Loading comments…'
    commentList.hidden = true
    commentList.replaceChildren()
    clearError(commentsError)
    retryCommentsButton.hidden = true
    try {
      const response = await api.getTaskComments(taskId)
      if (version !== appState.renderVersion || !commentsState.isConnected) return
      if (response.comments.length === 0) {
        commentsState.innerHTML = '<div class="empty-state"><h3>No comments yet.</h3><p>Start the conversation with your team.</p></div>'
        return
      }

      commentsState.hidden = true
      commentList.innerHTML = renderCommentList(response.comments, teamMembers)
      commentList.hidden = false
    } catch (error) {
      if (version !== appState.renderVersion) return
      if (redirectForExpiredSession(error)) return
      commentsState.hidden = true
      showError(commentsError, error)
      retryCommentsButton.hidden = false
    }
  }

  function populateTaskForm(value: TaskResponse): void {
    const title = editForm?.querySelector<HTMLInputElement>('input[name="title"]')
    const description = editForm?.querySelector<HTMLTextAreaElement>('textarea[name="description"]')
    const status = editForm?.querySelector<HTMLSelectElement>('select[name="status"]')
    const dueDate = editForm?.querySelector<HTMLInputElement>('input[name="dueDate"]')
    const assignee = editForm?.querySelector<HTMLSelectElement>('select[name="assigneeId"]')
    if (title) title.value = value.title
    if (description) description.value = value.description
    if (status) status.value = value.status
    if (dueDate) dueDate.value = toDateTimeLocal(value.dueDate)
    if (assignee) assignee.innerHTML = renderAssigneeOptions(teamMembers, value.assigneeId)
  }

  function updateTaskView(value: TaskResponse): void {
    const title = app.querySelector<HTMLElement>('#task-title')
    const description = app.querySelector<HTMLElement>('#task-description')
    const status = app.querySelector<HTMLElement>('#task-status')
    const assignee = app.querySelector<HTMLElement>('#task-assignee')
    const author = app.querySelector<HTMLElement>('#task-author')
    const dueDate = app.querySelector<HTMLElement>('#task-due-date')
    const createdAt = app.querySelector<HTMLElement>('#task-created-at')
    const updatedAt = app.querySelector<HTMLElement>('#task-updated-at')
    if (!title || !description || !status || !assignee || !author || !dueDate || !createdAt || !updatedAt) return

    title.textContent = value.title
    description.textContent = value.description || 'No description provided.'
    status.innerHTML = `<span class="task-status-badge task-status-badge--${value.status.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase()}">${escapeHtml(formatTaskStatus(value.status))}</span>`
    assignee.textContent = value.assigneeId
      ? memberDisplayName(teamMembers, value.assigneeId)
      : 'Unassigned'
    author.textContent = memberDisplayName(teamMembers, value.createdById)
    dueDate.textContent = value.dueDate ? formatDate(value.dueDate) || 'Date unavailable' : 'No due date'
    createdAt.textContent = formatTimestamp(value.createdAt)
    updatedAt.textContent = formatTimestamp(value.updatedAt)
    populateTaskForm(value)
  }

  async function loadTask(): Promise<void> {
    const loading = app.querySelector<HTMLElement>('#task-loading')
    const pageError = app.querySelector<HTMLElement>('#task-page-error')
    if (!loading || !pageError) return

    try {
      const projectsResponse = await api.getTeamProjects(teamId)
      if (version !== appState.renderVersion || !loading.isConnected) return
      project = projectsResponse.projects.find((item) =>
        item.id.toLowerCase() === projectId.toLowerCase() &&
        item.teamId.toLowerCase() === teamId.toLowerCase(),
      ) ?? null
      if (!project) throw new ApiError(404, 'The project was not found in this team.')

      const [tasksResponse, membersResponse] = await Promise.all([
        api.getProjectTasks(projectId),
        api.getTeamMembers(teamId),
      ])
      if (version !== appState.renderVersion || !loading.isConnected) return
      task = tasksResponse.tasks.find((item) => item.id.toLowerCase() === taskId.toLowerCase()) ?? null
      if (!task) throw new ApiError(404, 'The task was not found in this project.')
      teamMembers = membersResponse.members

      const projectName = app.querySelector<HTMLElement>('#task-project-name')
      const projectLink = app.querySelector<HTMLAnchorElement>('.back-link')
      const content = app.querySelector<HTMLElement>('#task-content')
      const controls = app.querySelector<HTMLElement>('#task-controls')
      if (!projectName || !projectLink || !content || !controls) return

      projectName.textContent = project.name
      projectLink.setAttribute('aria-label', `Back to ${project.name}`)
      controls.hidden = false
      updateTaskView(task)
      content.hidden = false
      loading.hidden = true
      void loadTaskLabels()
      void loadComments()
    } catch (error) {
      if (version !== appState.renderVersion) return
      if (redirectForExpiredSession(error)) return
      loading.hidden = true
      showError(pageError, error)
    }
  }

  async function refreshTaskDetails(): Promise<void> {
    const response = await api.getProjectTasks(projectId)
    const updatedTask = response.tasks.find((item) => item.id.toLowerCase() === taskId.toLowerCase())
    if (!updatedTask) throw new ApiError(404, 'The task was not found in this project.')
    task = updatedTask
    updateTaskView(updatedTask)
  }
}
