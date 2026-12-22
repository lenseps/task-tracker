const root = document.querySelector<HTMLElement>('#app')
if (!root) throw new Error('The application root element is missing.')

export const app: HTMLElement = root
