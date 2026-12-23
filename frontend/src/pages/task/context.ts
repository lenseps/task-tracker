import type { TaskResponse, TeamMemberResponse } from '../../api/types'
import type { PageContext } from '../../app/page-context'

export interface TaskPageContext extends PageContext {
  teamId: string
  projectId: string
  taskId: string
  getTask(): TaskResponse | null
  getMembers(): TeamMemberResponse[]
  updateTaskView(task: TaskResponse): void
  refreshTaskDetails(): Promise<void>
}
