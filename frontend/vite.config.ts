import { defineConfig, loadEnv } from 'vite';
import react from '@vitejs/plugin-react';

/** The policy of deploy/nginx.conf. Development needs inline scripts, so only the preview of a build uses it. */
const contentPolicy = "default-src 'self'; img-src 'self' data: blob:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '');
  const proxy = { '/api': { target: env.FMS_API_TARGET || 'http://127.0.0.1:5080', changeOrigin: false } };
  return {
    plugins: [react()],
    server: { host: 'localhost', port: 5173, strictPort: true, proxy },
    preview: { host: 'localhost', proxy, headers: { 'Content-Security-Policy': contentPolicy } },
  };
});
