import { readFileSync } from 'node:fs';
import { describe, expect, test } from 'vitest';

type Rgb = [number, number, number];

function readTokens(): Map<string, string> {
  const css = readFileSync(new URL('./tokens.css', import.meta.url), 'utf8');
  const tokens = new Map<string, string>();
  for (const match of css.matchAll(/(--[a-z0-9-]+)\s*:\s*([^;]+);/gi)) {
    tokens.set(match[1], match[2].trim());
  }
  return tokens;
}

function parseHex(value: string): Rgb | null {
  const match = /^#([0-9a-f]{6})$/i.exec(value);
  if (!match) return null;
  const hex = match[1];
  return [
    Number.parseInt(hex.slice(0, 2), 16),
    Number.parseInt(hex.slice(2, 4), 16),
    Number.parseInt(hex.slice(4, 6), 16),
  ];
}

function resolveColor(tokens: Map<string, string>, value: string): Rgb {
  const hex = parseHex(value);
  if (hex) return hex;

  const variable = /^var\(\s*(--[a-z0-9-]+)\s*\)$/i.exec(value);
  if (variable) {
    const resolved = tokens.get(variable[1]);
    if (!resolved) throw new Error(`Missing token: ${variable[1]}`);
    return resolveColor(tokens, resolved);
  }

  const mix = /^color-mix\(\s*in\s+srgb\s*,\s*(.+?)\s+(\d+(?:\.\d+)?)%\s*,\s*(.+?)\s*\)$/i.exec(value);
  if (mix) {
    const first = resolveColor(tokens, mix[1].trim());
    const weight = Number(mix[2]) / 100;
    const second = resolveColor(tokens, mix[3].trim());
    return [
      first[0] * weight + second[0] * (1 - weight),
      first[1] * weight + second[1] * (1 - weight),
      first[2] * weight + second[2] * (1 - weight),
    ];
  }

  throw new Error(`Unsupported colour value: ${value}`);
}

function relativeLuminance([r, g, b]: Rgb): number {
  const toLinear = (channel: number) => {
    const srgb = channel / 255;
    return srgb <= 0.04045 ? srgb / 12.92 : ((srgb + 0.055) / 1.055) ** 2.4;
  };
  return 0.2126 * toLinear(r) + 0.7152 * toLinear(g) + 0.0722 * toLinear(b);
}

function contrastRatio(tokens: Map<string, string>, foreground: string, background: string): number {
  const l1 = relativeLuminance(resolveColor(tokens, `var(${foreground})`));
  const l2 = relativeLuminance(resolveColor(tokens, `var(${background})`));
  return (Math.max(l1, l2) + 0.05) / (Math.min(l1, l2) + 0.05);
}

const tokens = readTokens();

const textPairs: [string, string][] = [
  ['--color-primary', '--color-surface'],
  ['--color-primary', '--color-page'],
  ['--color-primary', '--color-tint'],
  ['--color-primary', '--color-info-surface'],
  ['--color-primary', '--color-danger-surface'],
  ['--color-research', '--color-surface'],
  ['--color-research', '--color-page'],
  ['--color-research', '--color-research-surface'],
  ['--color-danger', '--color-surface'],
  ['--color-danger', '--color-page'],
  ['--color-danger', '--color-danger-surface'],
  ['--color-success-text', '--color-surface'],
  ['--color-success-text', '--color-page'],
  ['--color-success-text', '--color-success-surface'],
  ['--color-warning-text', '--color-surface'],
  ['--color-warning-text', '--color-page'],
  ['--color-warning-text', '--color-warning-surface'],
  ['--color-warning-text', '--color-danger-surface'],
  ['--color-text', '--color-surface'],
  ['--color-text', '--color-page'],
  ['--color-text', '--color-tint'],
  ['--color-text', '--color-info-surface'],
  ['--color-text', '--color-danger-surface'],
  ['--color-text-muted', '--color-surface'],
  ['--color-text-muted', '--color-page'],
  ['--color-text-muted', '--color-tint'],
  ['--color-text-muted', '--color-info-surface'],
  ['--color-text-muted', '--color-danger-surface'],
  ['--color-surface', '--color-primary'],
  ['--color-surface', '--color-primary-dark'],
  ['--color-surface', '--color-success'],
  ['--color-surface', '--color-success-text'],
  ['--color-tint', '--color-primary-dark'],
];

const largeNumberAndIconPairs: [string, string][] = [
  ['--color-primary', '--color-info-surface'],
  ['--color-research', '--color-research-surface'],
  ['--color-success', '--color-success-surface'],
  ['--color-success', '--color-surface'],
  ['--color-warning', '--color-warning-surface'],
  ['--color-warning', '--color-surface'],
  ['--color-danger', '--color-danger-surface'],
  ['--color-research-bar', '--color-tint'],
];

describe('token contrast', () => {
  test.each(textPairs)('%s on %s meets 4.5:1 for text', (foreground, background) => {
    expect(contrastRatio(tokens, foreground, background)).toBeGreaterThanOrEqual(4.5);
  });

  test.each(largeNumberAndIconPairs)('%s on %s meets 3:1 for icons and large bold numbers', (foreground, background) => {
    expect(contrastRatio(tokens, foreground, background)).toBeGreaterThanOrEqual(3);
  });
});
