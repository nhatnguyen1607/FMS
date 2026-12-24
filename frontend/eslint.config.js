import js from '@eslint/js';
import reactHooks from 'eslint-plugin-react-hooks';
import { defineConfig, globalIgnores } from 'eslint/config';
import globals from 'globals';
import tseslint from 'typescript-eslint';

const otherFeature = 'A feature must not import another feature. Move shared code to src/shared.';
const forbidOtherFeatures = regex => ({ 'no-restricted-imports': ['error', { patterns: [{ regex, message: otherFeature }] }] });

export default defineConfig([
  globalIgnores(['dist']),
  js.configs.recommended,
  tseslint.configs.recommended,
  reactHooks.configs.flat.recommended,
  {
    languageOptions: { globals: globals.browser },
    rules: { '@typescript-eslint/no-unused-vars': ['error', { ignoreRestSiblings: true }] },
  },
  { files: ['src/features/*/*.{ts,tsx}'], rules: forbidOtherFeatures('^\\.\\./(?!\\.\\./)') },
  { files: ['src/features/*/*/**/*.{ts,tsx}'], rules: forbidOtherFeatures('^\\.\\./\\.\\./(?!\\.\\./)') },
  {
    // Existing links between sign-in and the dashboard. Remove a file here once its shared code has moved. Do not add files.
    files: ['src/features/auth/AdministrationPage.tsx', 'src/features/auth/auth-api.ts', 'src/features/dashboard/DashboardPreview.tsx'],
    rules: { 'no-restricted-imports': 'off' },
  },
]);
