import { api } from '../../api/client'
import type { LabelResponse, TaskSearchFilters, TeamMemberResponse } from '../../api/types'
import type { PageContext } from '../../app/page-context'
import { clearError, escapeHtml, showError } from '../../utils/dom'
import { formatTaskStatus, isTaskStatus, memberDisplayName, toDateFilterBoundary } from '../../utils/format'

interface FilterValues {
  search: string
  status: string
  assigneeId: string
  labelId: string
  dueDateFrom: string
  dueDateTo: string
}

const emptyFilters = (): FilterValues => ({
  search: '',
  status: '',
  assigneeId: '',
  labelId: '',
  dueDateFrom: '',
  dueDateTo: '',
})

export interface ProjectSearchController {
  loadLabels(): Promise<void>
  setMembers(members: TeamMemberResponse[]): void
}

export function initializeProjectSearch(
  context: PageContext,
  teamId: string,
  projectId: string,
  onSearch: (query: TaskSearchFilters, hasFilters: boolean) => void,
): ProjectSearchController {
  const root = context.root
  const form = root.querySelector<HTMLFormElement>('#task-filter-form')
  const filterError = root.querySelector<HTMLElement>('#task-filter-error')
  const optionsError = root.querySelector<HTMLElement>('#task-filter-options-error')
  const activeFiltersElement = root.querySelector<HTMLElement>('#active-task-filters')
  const labelSelect = form?.querySelector<HTMLSelectElement>('select[name="labelId"]')
  const assigneeSelect = form?.querySelector<HTMLSelectElement>('select[name="assigneeId"]')
  if ([form, filterError, optionsError, activeFiltersElement, labelSelect, assigneeSelect].some((e) => !e)) {
    throw new Error('The task search template is incomplete.')
  }

  let activeFilters = emptyFilters()
  let members: TeamMemberResponse[] = []
  let labels: LabelResponse[] = []

  const readFilters = (): FilterValues => {
    const values = new FormData(form!)
    return {
      search: String(values.get('search') ?? '').trim(),
      status: String(values.get('status') ?? ''),
      assigneeId: String(values.get('assigneeId') ?? ''),
      labelId: String(values.get('labelId') ?? ''),
      dueDateFrom: String(values.get('dueDateFrom') ?? ''),
      dueDateTo: String(values.get('dueDateTo') ?? ''),
    }
  }

  const updateForm = (filters: FilterValues): void => {
    for (const [name, value] of Object.entries(filters)) {
      const field = form!.elements.namedItem(name)
      if (field instanceof HTMLInputElement || field instanceof HTMLSelectElement) field.value = value
    }
  }

  const renderActiveFilters = (): void => {
    const entries: Array<{ field: keyof FilterValues; label: string; value: string }> = []
    if (activeFilters.search) entries.push({ field: 'search', label: 'Title', value: activeFilters.search })
    if (activeFilters.status) {
      entries.push({
        field: 'status',
        label: 'Status',
        value: isTaskStatus(activeFilters.status) ? formatTaskStatus(activeFilters.status) : activeFilters.status,
      })
    }
    if (activeFilters.assigneeId) {
      const member = members.find((item) => item.userId === activeFilters.assigneeId)
      entries.push({
        field: 'assigneeId',
        label: 'Assignee',
        value: member ? memberDisplayName(members, member.userId, context.user.id) : 'Team member',
      })
    }
    if (activeFilters.labelId) {
      const label = labels.find((item) => item.id === activeFilters.labelId)
      entries.push({ field: 'labelId', label: 'Label', value: label?.name ?? 'Team label' })
    }
    if (activeFilters.dueDateFrom) {
      entries.push({ field: 'dueDateFrom', label: 'Due from', value: activeFilters.dueDateFrom })
    }
    if (activeFilters.dueDateTo) {
      entries.push({ field: 'dueDateTo', label: 'Due through', value: activeFilters.dueDateTo })
    }
    activeFiltersElement!.innerHTML = entries.map(({ field, label, value }) => `
      <span class="active-task-filter">
        <span>${escapeHtml(label)}: ${escapeHtml(value)}</span>
        <button type="button" data-clear-task-filter="${field}" aria-label="Clear ${escapeHtml(label)} filter">×</button>
      </span>
    `).join('')
    activeFiltersElement!.hidden = entries.length === 0
  }

  const applyFilters = (filters: FilterValues): void => {
    clearError(filterError!)
    if (filters.status && !isTaskStatus(filters.status)) {
      showError(filterError!, new Error('Choose a valid task status.'))
      return
    }
    let dueDateFrom: string | undefined
    let dueDateTo: string | undefined
    if (filters.dueDateFrom) {
      dueDateFrom = toDateFilterBoundary(filters.dueDateFrom, false) ?? undefined
      if (!dueDateFrom) {
        showError(filterError!, new Error('Enter a valid start date.'))
        return
      }
    }
    if (filters.dueDateTo) {
      dueDateTo = toDateFilterBoundary(filters.dueDateTo, true) ?? undefined
      if (!dueDateTo) {
        showError(filterError!, new Error('Enter a valid end date.'))
        return
      }
    }
    if (filters.dueDateFrom && filters.dueDateTo && filters.dueDateFrom > filters.dueDateTo) {
      showError(filterError!, new Error('The start date must be on or before the end date.'))
      return
    }

    activeFilters = filters
    const query: TaskSearchFilters = { projectId }
    if (filters.status && isTaskStatus(filters.status)) query.status = filters.status
    if (filters.assigneeId) query.assigneeId = filters.assigneeId
    if (filters.labelId) query.labelId = filters.labelId
    if (dueDateFrom) query.dueDateFrom = dueDateFrom
    if (dueDateTo) query.dueDateTo = dueDateTo
    if (filters.search) query.search = filters.search
    renderActiveFilters()
    onSearch(query, Object.values(filters).some(Boolean))
  }

  form!.addEventListener('submit', (event) => {
    event.preventDefault()
    applyFilters(readFilters())
  })
  root.querySelector('#reset-task-filters')?.addEventListener('click', () => {
    form!.reset()
    applyFilters(emptyFilters())
  })
  activeFiltersElement!.addEventListener('click', (event) => {
    if (!(event.target instanceof Element)) return
    const field = event.target.closest<HTMLButtonElement>('[data-clear-task-filter]')?.dataset.clearTaskFilter
    if (!field || !(field in activeFilters)) return
    const updated = { ...activeFilters, [field]: '' }
    updateForm(updated)
    applyFilters(updated)
  })

  return {
    setMembers(value) {
      members = value
      assigneeSelect!.innerHTML = [
        '<option value="">Any assignee</option>',
        ...members.map((member) =>
          `<option value="${escapeHtml(member.userId)}">${escapeHtml(memberDisplayName(members, member.userId, context.user.id))}</option>`,
        ),
      ].join('')
    },
    async loadLabels() {
      labelSelect!.disabled = true
      labelSelect!.innerHTML = '<option value="">Loading labels…</option>'
      clearError(optionsError!)
      try {
        const response = await api.getTeamLabels(teamId)
        if (!context.isActive()) return
        labels = response.labels
        labelSelect!.innerHTML = [
          '<option value="">Any label</option>',
          ...labels.map((label) =>
            `<option value="${escapeHtml(label.id)}">${escapeHtml(label.name)}</option>`,
          ),
        ].join('')
        labelSelect!.disabled = false
      } catch (error) {
        if (context.onSessionExpired(error) || !context.isActive()) return
        labelSelect!.innerHTML = '<option value="">Label filter unavailable</option>'
        showError(optionsError!, error)
      }
    },
  }
}
