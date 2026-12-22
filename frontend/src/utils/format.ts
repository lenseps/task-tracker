import type { TaskRequest, TaskResponse, TeamMemberResponse } from '../api/types'
import { appState } from '../app/state'
import { escapeHtml, showError } from './dom'

export function initials(value: string): string {
  const parts = value.trim().split(/[\s@._-]+/).filter(Boolean)
  return parts.slice(0, 2).map((part) => part.charAt(0).toUpperCase()).join('') || 'U'
}

export function formatDate(value: string): string {
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return ''
  return new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' }).format(date)
}

export function formatTimestamp(value: string): string {
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return 'Unavailable'
  return new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' }).format(date)
}

export function toDateTimeLocal(value: string | null): string {
  if (!value) return ''
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return ''
  const pad = (part: number): string => String(part).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`
}

export function parseDueDate(value: string): string | null {
  if (!value) return null
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? null : date.toISOString()
}

export function isTaskStatus(value: string): value is TaskResponse['status'] {
  return value === 'ToDo' || value === 'InProgress' || value === 'InReview' || value === 'Done'
}

export function toDateFilterBoundary(value: string, endOfDay: boolean): string | null {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return null
  const time = endOfDay ? 'T23:59:59.999' : 'T00:00:00'
  const date = new Date(`${value}${time}`)
  if (Number.isNaN(date.getTime())) return null
  const localDate = [
    String(date.getFullYear()).padStart(4, '0'),
    String(date.getMonth() + 1).padStart(2, '0'),
    String(date.getDate()).padStart(2, '0'),
  ].join('-')
  if (localDate !== value) return null
  return date.toISOString()
}

export function readTaskRequest(values: FormData, errorElement: HTMLElement): TaskRequest | null {
  const title = String(values.get('title') ?? '').trim()
  const description = String(values.get('description') ?? '').trim()
  const status = String(values.get('status') ?? '')
  const dueDateValue = String(values.get('dueDate') ?? '')
  const assigneeIdValue = String(values.get('assigneeId') ?? '')

  if (!title || !description) {
    showError(errorElement, new Error('Task title and description are required.'))
    return null
  }
  if (!isTaskStatus(status)) {
    showError(errorElement, new Error('Choose a valid task status.'))
    return null
  }
  const dueDate = parseDueDate(dueDateValue)
  if (dueDateValue && !dueDate) {
    showError(errorElement, new Error('Enter a valid due date.'))
    return null
  }

  return {
    title,
    description,
    status,
    dueDate,
    assigneeId: assigneeIdValue || null,
  }
}

export function formatTaskStatus(status: TaskResponse['status']): string {
  return status.replace(/([a-z])([A-Z])/g, '$1 $2')
}

export function memberDisplayName(members: TeamMemberResponse[], userId: string): string {
  const member = members.find((item) => item.userId.toLowerCase() === userId.toLowerCase())
  if (!member) return 'Member information unavailable'
  const name = member.userName?.trim() || member.email || 'Team member'
  return member.userId.toLowerCase() === appState.currentUser?.id.toLowerCase() ? `${name} (you)` : name
}

export function renderAssigneeOptions(
  members: TeamMemberResponse[],
  selectedId: string | null,
): string {
  const hasSelectedMember = selectedId !== null &&
    members.some((member) => member.userId.toLowerCase() === selectedId.toLowerCase())
  const options = [
    `<option value=""${selectedId === null ? ' selected' : ''}>Unassigned</option>`,
    ...members.map((member) => {
      const name = member.userName?.trim() || member.email || 'Team member'
      const email = member.userName && member.email ? ` (${member.email})` : ''
      const selected = member.userId.toLowerCase() === selectedId?.toLowerCase()
        ? ' selected'
        : ''
      return `<option value="${escapeHtml(member.userId)}"${selected}>${escapeHtml(`${name}${email}`)}</option>`
    }),
  ]

  if (selectedId !== null && !hasSelectedMember) {
    options.push(`<option value="${escapeHtml(selectedId)}" selected>Unavailable team member</option>`)
  }
  return options.join('')
}
