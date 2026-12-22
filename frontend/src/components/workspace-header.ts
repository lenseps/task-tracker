import { appState } from '../app/state'
import { escapeHtml } from '../utils/dom'
import { initials } from '../utils/format'

export function renderWorkspaceHeader(): string {
  const userName = appState.currentUser?.userName ?? ''
  const email = appState.currentUser?.email ?? ''
  return `
    <header class="topbar">
      <a class="brand" href="/teams" data-route>
        <span class="brand-mark" aria-hidden="true">T</span>
        <span>TaskTracker</span>
      </a>
      <div class="topbar__account">
        <span class="avatar" aria-hidden="true">${escapeHtml(initials(userName || email))}</span>
        <span class="account-name">${escapeHtml(userName)}</span>
        <button class="button button--quiet button--small" id="logout-button" type="button">Sign out</button>
      </div>
    </header>
  `
}
