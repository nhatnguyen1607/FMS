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
]);
