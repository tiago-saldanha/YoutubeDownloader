import { fileURLToPath, URL } from 'node:url'
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig(({ command }) => {
  const target = process.env.YTD_API_ORIGIN ?? 'http://localhost:5167'

  return {
    plugins: [react(), tailwindcss()],
    base: command === 'build' ? '/client/' : '/',
    resolve: { alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) } },
    build: { outDir: '../YoutubeDownloader.Web/wwwroot/client', emptyOutDir: true },
    server: {
      proxy: {
        '/api': { target },
        '/hubs': { target, ws: true },
      },
    },
  }
})
