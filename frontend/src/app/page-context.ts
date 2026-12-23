import type { UserResponse } from '../api/types'

export interface PageContext {
  root: HTMLElement
  user: UserResponse
  isActive(): boolean
  onSessionExpired(error: unknown): boolean
}
