import { readdirSync, readFileSync } from 'node:fs';
import { join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import ts from 'typescript';
import { describe, expect, test } from 'vitest';
import { compareRoles, roleLabels, roleOrder, superAdminLabel } from './roles';

function listSourceFiles(dir: string): string[] {
  const files: string[] = [];
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const fullPath = join(dir, entry.name);
    if (entry.isDirectory()) {
      files.push(...listSourceFiles(fullPath));
    } else if (/\.(ts|tsx|js|jsx)$/.test(entry.name)) {
      files.push(fullPath);
    }
  }
  return files;
}

function findRoleNameLiterals(filePath: string, source: string, roleNames: ReadonlySet<string>): string[] {
  const kind = filePath.endsWith('x') ? ts.ScriptKind.TSX : ts.ScriptKind.TS;
  const sourceFile = ts.createSourceFile(filePath, source, ts.ScriptTarget.Latest, true, kind);
  const matches: string[] = [];

  function visit(node: ts.Node) {
    if (ts.isStringLiteral(node) || ts.isNoSubstitutionTemplateLiteral(node) || ts.isJsxText(node)) {
      const value = node.text.trim().replace(/\s+/g, ' ');
      if (value && roleNames.has(value.toLocaleLowerCase('vi-VN'))) {
        matches.push(value);
      }
    }
    ts.forEachChild(node, visit);
  }

  visit(sourceFile);
  return matches;
}

describe('roles', () => {
  const canonicalNames = new Set(
    [...Object.values(roleLabels), superAdminLabel].map(name => name.toLocaleLowerCase('vi-VN')),
  );

  test('exports canonical role names and order', () => {
    expect(roleLabels).toEqual({
      Dean: 'Trưởng khoa',
      ViceDean: 'Phó Trưởng khoa',
      DepartmentHead: 'Trưởng Bộ môn',
      Lecturer: 'Giảng viên',
      Secretary: 'Giáo vụ Khoa',
      Admin: 'Admin IT',
    });
    expect(superAdminLabel).toBe('Super Admin');
    expect(roleOrder).toEqual(['Dean', 'ViceDean', 'DepartmentHead', 'Lecturer', 'Secretary', 'Admin']);
    expect([...roleOrder].reverse().sort(compareRoles)).toEqual(roleOrder);
  });

  test('detects standalone role names while ignoring running prose', () => {
    const sample = [
      `const a = '${roleLabels.Dean}';`,
      `const b = \`${superAdminLabel}\`;`,
      `const c = 'Hãy liên hệ ${roleLabels.Dean} hoặc ${roleLabels.Admin}.';`,
      `export const view = <span title="${roleLabels.Admin}">${roleLabels.Lecturer.replace(' ', '\n  ')}</span>;`,
    ].join('\n');

    expect(findRoleNameLiterals('sample.tsx', sample, canonicalNames)).toEqual([
      roleLabels.Dean,
      superAdminLabel,
      roleLabels.Admin,
      roleLabels.Lecturer,
    ]);
  });

  test('keeps role names out of standalone strings and JSX text in features and app', () => {
    const srcDir = fileURLToPath(new URL('..', import.meta.url));
    const files = [
      ...listSourceFiles(join(srcDir, 'features')),
      ...listSourceFiles(join(srcDir, 'app')),
    ];
    const violations = files.flatMap(file =>
      findRoleNameLiterals(file, readFileSync(file, 'utf8'), canonicalNames)
        .map(text => `${relative(srcDir, file)}: ${text}`),
    );

    expect(violations).toEqual([]);
  });
});
