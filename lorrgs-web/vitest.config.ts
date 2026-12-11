import { defineConfig } from 'vitest/config';
import { svelte } from '@sveltejs/vite-plugin-svelte';

export default defineConfig({
  plugins: [svelte()],
  resolve: {
    conditions: ['browser']
  },
  test: {
    reporters: [['default', { isTTY: false }]],
    environment: 'jsdom',
    setupFiles: ['./src/setupTests.ts'],
    coverage: {
      provider: 'v8',
      reportsDirectory: './coverage',
      reporter: ['text', 'html', 'json-summary', 'json'],
      include: ['src/**/*.{ts,svelte}'],
      exclude: ['src/**/*.test.ts', 'src/setupTests.ts'],
      thresholds: {
        // Vitest 5: perFile must be set on each glob threshold set; the top-level flag no longer applies to them.
        'src/**/*.svelte': {
          perFile: true,
          lines: 80,
          statements: 80,
          branches: 80
        }
      }
    }
  }
});
