import type { CommentResponse, LabelResponse, ProjectResponse, TaskResponse, TeamListItemResponse, TeamMemberResponse } from '../api/types'
import { escapeHtml } from '../utils/dom'
import { formatDate, formatTaskStatus, formatTimestamp, initials, memberDisplayName } from '../utils/format'

export function renderTeamCards(teams: TeamListItemResponse[]): string {
  return teams.map((team) => `
    <a class="team-card" href="/teams/${encodeURIComponent(team.id)}" data-route>
      <div class="team-card__top">
        <span class="team-icon" aria-hidden="true">${escapeHtml(initials(team.name))}</span>
        <span class="role-badge role-badge--${team.role === 'Owner' ? 'owner' : 'member'}">
          ${escapeHtml(team.role)}
        </span>
      </div>
      <h3>${escapeHtml(team.name)}</h3>
      <p class="team-card__description">${escapeHtml(team.description)}</p>
      <div class="team-card__footer">
        <span>View team&nbsp; →</span>
        <span>${escapeHtml(formatDate(team.createdAt))}</span>
      </div>
    </a>
  `).join('')
}

export function renderProjectCards(teamId: string, projects: ProjectResponse[]): string {
  return projects.map((project) => `
    <a class="team-card project-card" href="/teams/${encodeURIComponent(teamId)}/projects/${encodeURIComponent(project.id)}" data-route>
      <div class="team-card__top">
        <span class="team-icon" aria-hidden="true">${escapeHtml(initials(project.name))}</span>
        <span class="project-card__arrow" aria-hidden="true">↗</span>
      </div>
      <h3>${escapeHtml(project.name)}</h3>
      <p class="team-card__description">${escapeHtml(project.description || 'No description provided.')}</p>
      <div class="team-card__footer">
        <span>Open project&nbsp; →</span>
        <span>${escapeHtml(formatDate(project.createdAt))}</span>
      </div>
    </a>
  `).join('')
}

export function renderMemberList(
  members: TeamMemberResponse[],
  canManage: boolean,
  currentUserId: string,
): string {
  if (members.length === 0) {
    return '<div class="empty-state"><h3>No team members were found.</h3></div>'
  }

  const ownerCount = members.filter((member) => member.role === 'Owner').length
  return members.map((member) => {
    const isCurrentUser = member.userId.toLowerCase() === currentUserId.toLowerCase()
    const canRemove = canManage && !isCurrentUser &&
      (member.role !== 'Owner' || ownerCount > 1)
    const userName = member.userName || 'Username unavailable'
    const memberEmail = member.email || 'Email unavailable'
    const joinedAt = formatDate(member.joinedAt) || 'Date unavailable'

    return `
      <article class="member-row">
        <div class="member-identity">
          <strong>${escapeHtml(userName)}${isCurrentUser ? ' <span class="you-label">(you)</span>' : ''}</strong>
          <span>${escapeHtml(memberEmail)}</span>
        </div>
        <div class="member-role">
          <span class="member-field-label">Role</span>
          <span class="role-badge role-badge--${member.role === 'Owner' ? 'owner' : 'member'}">${escapeHtml(member.role)}</span>
        </div>
        <div class="member-joined">
          <span class="member-field-label">Joined</span>
          <span>${escapeHtml(joinedAt)}</span>
        </div>
        <div class="member-actions">
          ${canRemove
            ? `<button class="button button--quiet button--small" type="button" data-remove-member="${escapeHtml(member.userId)}">Remove</button>`
            : ''}
        </div>
      </article>
    `
  }).join('')
}

export function renderTaskList(
  tasks: TaskResponse[],
  teamId: string,
  projectId: string,
  members: TeamMemberResponse[],
  currentUserId: string,
): string {
  if (tasks.length === 0) {
    return '<div class="empty-state"><h3>This project doesn’t have any tasks yet.</h3></div>'
  }

  return tasks.map((task) => `
    <a class="task-row task-card" href="/teams/${encodeURIComponent(teamId)}/projects/${encodeURIComponent(projectId)}/tasks/${encodeURIComponent(task.id)}" data-route>
      <div class="task-summary">
        <h3>${escapeHtml(task.title)}</h3>
        ${task.description ? `<p>${escapeHtml(task.description)}</p>` : ''}
      </div>
      <div class="task-status">
        <span class="task-field-label">Status</span>
        <span class="task-status-badge task-status-badge--${task.status.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase()}">
          ${escapeHtml(formatTaskStatus(task.status))}
        </span>
      </div>
      <div class="task-meta">
        <span class="task-field-label">Assignee</span>
        <span>${escapeHtml(task.assigneeId ? memberDisplayName(members, task.assigneeId, currentUserId) : 'Unassigned')}</span>
      </div>
      <div class="task-meta">
        <span class="task-field-label">Due date</span>
        <span>${escapeHtml(task.dueDate ? formatDate(task.dueDate) || 'Date unavailable' : 'No due date')}</span>
      </div>
      <span class="task-open-hint">Open task&nbsp; →</span>
    </a>
  `).join('')
}

export function renderCommentList(
  comments: CommentResponse[],
  members: TeamMemberResponse[],
  currentUserId: string,
): string {
  return comments.map((comment) => {
    const author = memberDisplayName(members, comment.authorId, currentUserId)
    return `
      <li class="comment-card">
        <article>
          <header class="comment-card__header">
            <div>
              <strong class="comment-card__author">${escapeHtml(author)}</strong>
              <time datetime="${escapeHtml(comment.createdAt)}">${escapeHtml(formatTimestamp(comment.createdAt))}</time>
            </div>
            <button
              class="button button--quiet button--small comment-card__delete"
              type="button"
              data-comment-id="${escapeHtml(comment.id)}"
              aria-label="Delete comment by ${escapeHtml(author)}"
            >Delete</button>
          </header>
          <p class="comment-card__content">${escapeHtml(comment.content)}</p>
        </article>
      </li>
    `
  }).join('')
}

export function labelColorSwatch(color: string): string {
  return `<span class="label-color-swatch" data-label-color="${escapeHtml(color)}" aria-hidden="true"></span>`
}

export function applyLabelSwatches(container: ParentNode): void {
  container.querySelectorAll<HTMLElement>('[data-label-color]').forEach((swatch) => {
    swatch.style.backgroundColor = swatch.dataset.labelColor ?? ''
  })
}

export function renderTeamLabelCards(labels: LabelResponse[], canEdit: boolean): string {
  return labels.map((label) => `
    <article class="team-label-card">
      <span class="label-chip">
        ${labelColorSwatch(label.color)}
        <span>${escapeHtml(label.name)}</span>
      </span>
      ${canEdit
        ? `<button class="button button--quiet button--small" type="button" data-edit-label-id="${escapeHtml(label.id)}">Edit</button>`
        : ''}
    </article>
  `).join('')
}

export function renderTaskLabelCards(labels: LabelResponse[]): string {
  if (labels.length === 0) {
    return '<li class="task-labels-empty">No labels assigned to this task.</li>'
  }

  return labels.map((label) => `
    <li class="task-label-item">
      <span class="label-chip">
        ${labelColorSwatch(label.color)}
        <span>${escapeHtml(label.name)}</span>
      </span>
      <button
        class="button button--quiet button--small"
        type="button"
        data-remove-task-label="${escapeHtml(label.id)}"
        aria-label="Remove ${escapeHtml(label.name)} label from task"
      >Remove</button>
    </li>
  `).join('')
}

export function renderAssignableLabelOptions(
  teamLabels: LabelResponse[],
  taskLabels: LabelResponse[],
): string {
  const assignedIds = new Set(taskLabels.map((label) => label.id.toLowerCase()))
  const availableLabels = teamLabels.filter((label) => !assignedIds.has(label.id.toLowerCase()))
  if (availableLabels.length === 0) {
    return '<option value="" selected disabled>No labels available</option>'
  }

  return [
    '<option value="" selected disabled>Choose a label</option>',
    ...availableLabels.map((label) =>
      `<option value="${escapeHtml(label.id)}">${escapeHtml(label.name)}</option>`,
    ),
  ].join('')
}
