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
