import { loadEnv, defineConfig } from 'vite'

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, '.', '')

  return {
    server: {
      proxy: {
        '/api': {
          target: env.TASKTRACKER_API_PROXY || 'https://localhost:7211',
          changeOrigin: true,
          secure: false,
        },
      },
    },
    build: {
      outDir: '../src/TaskTracker.Api/wwwroot',
      emptyOutDir: true,
    },
  }
})
