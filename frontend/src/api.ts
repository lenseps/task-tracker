export interface UserResponse {
  id: string
  email: string
  userName: string
}

export interface TeamListItemResponse {
  id: string
  name: string
  description: string
  role: 'Owner' | 'Member'
  createdAt: string
}

export interface TeamListResponse {
  teams: TeamListItemResponse[]
}

export interface TeamResponse {
  id: string
  name: string
  description: string
  createdAt: string
}

export interface TeamMemberResponse {
  userId: string
  email: string | null
  userName: string | null
  role: 'Owner' | 'Member'
  joinedAt: string
}

export interface TeamMemberListResponse {
  members: TeamMemberResponse[]
}

export interface ProjectResponse {
  id: string
  teamId: string
  name: string
  description: string
  createdAt: string
}

export interface ProjectListResponse {
  projects: ProjectResponse[]
}

export interface TaskResponse {
  id: string
  projectId: string
  title: string
  description: string
  assigneeId: string | null
  createdById: string
  status: 'ToDo' | 'InProgress' | 'InReview' | 'Done'
  createdAt: string
  updatedAt: string
  dueDate: string | null
}

export interface TaskListResponse {
  tasks: TaskResponse[]
}

export interface TaskRequest {
  title: string
  description: string
  status: TaskResponse['status']
  assigneeId: string | null
  dueDate: string | null
}

export interface TaskSearchFilters {
  projectId: string
  status?: TaskResponse['status']
  assigneeId?: string
  labelId?: string
  dueDateFrom?: string
  dueDateTo?: string
  search?: string
}

export interface CommentResponse {
  id: string
  taskItemId: string
  authorId: string
  content: string
  createdAt: string
}

export interface CommentListResponse {
  comments: CommentResponse[]
}

export interface LabelResponse {
  id: string
  teamId: string
  name: string
  color: string
}

export interface LabelListResponse {
  labels: LabelResponse[]
}

export interface ValidationErrors {
  [field: string]: string[]
}

type ErrorPayload = {
  detail?: unknown
  title?: unknown
  errors?: unknown
}

export class ApiError extends Error {
  readonly status: number
  readonly validationErrors: ValidationErrors

  constructor(
    status: number,
    message: string,
    validationErrors: ValidationErrors = {},
  ) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.validationErrors = validationErrors
  }
}

const apiBaseUrl = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/+$/, '')

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

function readValidationErrors(value: unknown): ValidationErrors {
  if (!isRecord(value)) return {}

  return Object.fromEntries(
    Object.entries(value).map(([field, messages]) => [
      field,
      Array.isArray(messages)
        ? messages.filter((message): message is string => typeof message === 'string')
        : typeof messages === 'string'
          ? [messages]
          : [],
    ]),
  )
}

function defaultErrorMessage(status: number): string {
  switch (status) {
    case 401:
      return 'Please sign in to continue.'
    case 403:
      return "You don't have permission to do that."
    case 404:
      return 'The requested resource was not found.'
    case 409:
      return 'This change conflicts with the current resource state. Refresh the page and try again.'
    case 400:
      return 'Please review the information and try again.'
    default:
      return 'The request could not be completed. Please try again.'
  }
}

function createApiError(status: number, payload: unknown): ApiError {
  if (isRecord(payload)) {
    const body = payload as ErrorPayload
    const validationErrors = readValidationErrors(body.errors)
    const hasValidationErrors = Object.values(validationErrors).some((messages) => messages.length > 0)
    const detail = typeof body.detail === 'string' ? body.detail : undefined
    const title = typeof body.title === 'string' ? body.title : undefined

    return new ApiError(
      status,
      detail || (hasValidationErrors ? 'Please review the highlighted fields.' : title) || defaultErrorMessage(status),
      validationErrors,
    )
  }

  return new ApiError(status, typeof payload === 'string' && payload ? payload : defaultErrorMessage(status))
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  if (init.body && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }

  let response: Response
  try {
    response = await fetch(`${apiBaseUrl}${path}`, {
      ...init,
      headers,
      credentials: 'include',
    })
  } catch (error) {
    if (error instanceof TypeError) {
      throw new ApiError(0, 'Could not connect to TaskTracker. Check that the API is running.')
    }
    throw error
  }

  const responseText = await response.text()
  let payload: unknown
  if (responseText) {
    try {
      payload = JSON.parse(responseText) as unknown
    } catch {
      payload = responseText
    }
  }

  if (!response.ok) {
    throw createApiError(response.status, payload)
  }

  if (response.status === 204) {
    return undefined as T
  }

  if (responseText && typeof payload === 'string') {
    throw new ApiError(response.status, 'The server returned an unexpected response.')
  }

  return payload as T
}

function postJson<T>(path: string, body: unknown): Promise<T> {
  return request<T>(path, {
    method: 'POST',
    body: JSON.stringify(body),
  })
}

export const api = {
  login(email: string, password: string): Promise<UserResponse> {
    return postJson<UserResponse>('/api/auth/login', { email, password })
  },

  register(email: string, userName: string, password: string): Promise<UserResponse> {
    return postJson<UserResponse>('/api/auth/register', { email, userName, password })
  },

  getCurrentUser(): Promise<UserResponse> {
    return request<UserResponse>('/api/auth/me')
  },

  logout(): Promise<void> {
    return request<void>('/api/auth/logout', { method: 'POST' })
  },

  getTeams(): Promise<TeamListResponse> {
    return request<TeamListResponse>('/api/teams')
  },

  createTeam(name: string, description: string): Promise<TeamResponse> {
    return postJson<TeamResponse>('/api/teams', { name, description })
  },

  getTeam(teamId: string): Promise<TeamResponse> {
    return request<TeamResponse>(`/api/teams/${encodeURIComponent(teamId)}`)
  },

  getTeamMembers(teamId: string): Promise<TeamMemberListResponse> {
    return request<TeamMemberListResponse>(`/api/teams/${encodeURIComponent(teamId)}/members`)
  },

  addTeamMember(teamId: string, email: string): Promise<TeamMemberResponse> {
    return postJson<TeamMemberResponse>(
      `/api/teams/${encodeURIComponent(teamId)}/members`,
      { email },
    )
  },

  removeTeamMember(teamId: string, userId: string): Promise<void> {
    return request<void>(
      `/api/teams/${encodeURIComponent(teamId)}/members/${encodeURIComponent(userId)}`,
      { method: 'DELETE' },
    )
  },

  getTeamProjects(teamId: string): Promise<ProjectListResponse> {
    return request<ProjectListResponse>(
      `/api/teams/${encodeURIComponent(teamId)}/projects`,
    )
  },

  createProject(teamId: string, name: string, description: string): Promise<ProjectResponse> {
    return postJson<ProjectResponse>(
      `/api/teams/${encodeURIComponent(teamId)}/projects`,
      { name, description },
    )
  },

  updateProject(projectId: string, name: string, description: string): Promise<ProjectResponse> {
    return request<ProjectResponse>(`/api/projects/${encodeURIComponent(projectId)}`, {
      method: 'PUT',
      body: JSON.stringify({ name, description }),
    })
  },

  deleteProject(projectId: string): Promise<void> {
    return request<void>(`/api/projects/${encodeURIComponent(projectId)}`, {
      method: 'DELETE',
    })
  },

  getProjectTasks(projectId: string): Promise<TaskListResponse> {
    return request<TaskListResponse>(
      `/api/projects/${encodeURIComponent(projectId)}/tasks`,
    )
  },

  searchTasks(filters: TaskSearchFilters): Promise<TaskListResponse> {
    const query = new URLSearchParams()
    query.set('projectId', filters.projectId)
    if (filters.status) query.set('status', filters.status)
    if (filters.assigneeId) query.set('assigneeId', filters.assigneeId)
    if (filters.labelId) query.set('labelId', filters.labelId)
    if (filters.dueDateFrom) query.set('dueDateFrom', filters.dueDateFrom)
    if (filters.dueDateTo) query.set('dueDateTo', filters.dueDateTo)
    const search = filters.search?.trim()
    if (search) query.set('search', search)
    return request<TaskListResponse>(`/api/tasks?${query.toString()}`)
  },

  createTask(projectId: string, task: TaskRequest): Promise<TaskResponse> {
    return postJson<TaskResponse>(
      `/api/projects/${encodeURIComponent(projectId)}/tasks`,
      task,
    )
  },

  updateTask(taskId: string, task: TaskRequest): Promise<TaskResponse> {
    return request<TaskResponse>(`/api/tasks/${encodeURIComponent(taskId)}`, {
      method: 'PUT',
      body: JSON.stringify(task),
    })
  },

  deleteTask(taskId: string): Promise<void> {
    return request<void>(`/api/tasks/${encodeURIComponent(taskId)}`, {
      method: 'DELETE',
    })
  },

  getTaskComments(taskId: string): Promise<CommentListResponse> {
    return request<CommentListResponse>(
      `/api/tasks/${encodeURIComponent(taskId)}/comments`,
    )
  },

  createComment(taskId: string, content: string): Promise<CommentResponse> {
    return postJson<CommentResponse>(
      `/api/tasks/${encodeURIComponent(taskId)}/comments`,
      { content },
    )
  },

  deleteComment(commentId: string): Promise<void> {
    return request<void>(`/api/comments/${encodeURIComponent(commentId)}`, {
      method: 'DELETE',
    })
  },

  getTeamLabels(teamId: string): Promise<LabelListResponse> {
    return request<LabelListResponse>(`/api/teams/${encodeURIComponent(teamId)}/labels`)
  },

  createLabel(teamId: string, name: string, color: string): Promise<LabelResponse> {
    return postJson<LabelResponse>(
      `/api/teams/${encodeURIComponent(teamId)}/labels`,
      { name, color },
    )
  },

  updateLabel(labelId: string, name: string, color: string): Promise<LabelResponse> {
    return request<LabelResponse>(`/api/labels/${encodeURIComponent(labelId)}`, {
      method: 'PUT',
      body: JSON.stringify({ name, color }),
    })
  },

  getTaskLabels(taskId: string): Promise<LabelListResponse> {
    return request<LabelListResponse>(`/api/tasks/${encodeURIComponent(taskId)}/labels`)
  },

  assignTaskLabel(taskId: string, labelId: string): Promise<LabelResponse> {
    return request<LabelResponse>(
      `/api/tasks/${encodeURIComponent(taskId)}/labels/${encodeURIComponent(labelId)}`,
      { method: 'POST' },
    )
  },

  removeTaskLabel(taskId: string, labelId: string): Promise<void> {
    return request<void>(
      `/api/tasks/${encodeURIComponent(taskId)}/labels/${encodeURIComponent(labelId)}`,
      { method: 'DELETE' },
    )
  },
}
