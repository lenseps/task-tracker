import { ApiError } from '../api/client'

export function escapeHtml(value: string): string {
  return value.replace(/[&<>"']/g, (character) => {
    const entities: Record<string, string> = {
      '&': '&amp;',
      '<': '&lt;',
      '>': '&gt;',
      '"': '&quot;',
      "'": '&#39;',
    }
    return entities[character] ?? character
  })
}

export function errorMarkup(error: unknown): string {
  const apiError = error instanceof ApiError
    ? error
    : new ApiError(0, error instanceof Error ? error.message : 'Something went wrong.')
  const validationMessages = Object.entries(apiError.validationErrors)
    .flatMap(([field, messages]) => messages.map((message) => `${field}: ${message}`))
    .map((message) => `<li>${escapeHtml(message)}</li>`)
    .join('')

  return `
    <div class="alert alert--error" role="alert">
      <p>${escapeHtml(apiError.message)}</p>
      ${validationMessages ? `<ul>${validationMessages}</ul>` : ''}
    </div>
  `
}

export function showError(element: HTMLElement, error: unknown): void {
  element.innerHTML = errorMarkup(error)
  element.hidden = false
}

export function clearError(element: HTMLElement): void {
  element.replaceChildren()
  element.hidden = true
}
