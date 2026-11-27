import { defineConfig } from 'vite';
import { svelte } from '@sveltejs/vite-plugin-svelte';

// У dev-режимі запити /api проксуються на бота (за замовчуванням локальний запуск ASP.NET).
// У проді те саме робить nginx контейнера сайту (nginx.conf), тож сайт і API — один origin, CORS не потрібен.
export default defineConfig({
  plugins: [svelte()],
  server: {
    proxy: {
      '/api': {
        target: process.env.API_TARGET ?? 'http://localhost:5000',
        changeOrigin: true,
      },
    },
  },
});
