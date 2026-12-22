type RenderRoute = () => void

let renderRoute: RenderRoute | null = null

export function configureNavigation(render: RenderRoute): void {
  renderRoute = render
}

export function navigate(path: string, replace = false): void {
  if (replace) {
    window.history.replaceState({}, '', path)
  } else {
    window.history.pushState({}, '', path)
  }
  renderRoute?.()
}
