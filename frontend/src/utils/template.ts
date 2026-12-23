import { escapeHtml } from './dom'

export function renderTemplate(
  template: string,
  values: Record<string, string>,
): string {
  return template.replace(/\{\{(\w+)\}\}/g, (_match, key: string) =>
    escapeHtml(values[key] ?? ''),
  )
}

export function mountTemplate(root: ParentNode, selector: string, template: string): void {
  const placeholder = root.querySelector(selector)
  if (!placeholder) throw new Error(`Template placeholder '${selector}' was not found.`)

  const fragment = document.createElement('template')
  fragment.innerHTML = template
  placeholder.replaceWith(fragment.content.cloneNode(true))
}
