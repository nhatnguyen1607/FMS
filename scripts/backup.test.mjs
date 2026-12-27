import assert from 'node:assert/strict';
import { mkdtemp, readFile, readdir, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { copyMissing, findBrokenFiles, findExpired, listBackups, nameBackup, readSetting } from './backup-lib.mjs';

const keep = { days: 30, years: 5 };
const today = new Date(2032, 0, 15, 2, 0, 0);

async function withFolder(work) {
  const folder = await mkdtemp(join(tmpdir(), 'fms-backup-'));
  try { await work(folder); } finally { await rm(folder, { recursive: true }); }
}

test('keeps 30 days, then the first backup of every month for five years', () => {
  const names = ['2026-12-01_020000', '2027-01-20_020000', '2027-01-21_020000', '2031-11-01_020000', '2031-11-02_020000',
    '2031-12-01_020000', '2031-12-15_020000', '2031-12-17_020000', '2032-01-15_020000'];
  assert.deepEqual(findExpired(names, today, keep), ['2026-12-01_020000', '2027-01-21_020000', '2031-11-02_020000', '2031-12-15_020000']);
});

test('the newest backup stays, however old it is', () => {
  assert.deepEqual(findExpired(['2020-01-01_020000', '2020-01-02_020000'], today, keep), ['2020-01-01_020000']);
  assert.deepEqual(findExpired([], today, keep), []);
});

test('copies only what is new and repairs a file with another size', () => withFolder(async folder => {
  const [from, to] = [join(folder, 'from'), join(folder, 'to')];
  await copyMissing(folder, from);
  await writeFile(join(from, 'a.pdf'), 'first');
  await writeFile(join(from, 'b.pdf'), 'second');
  assert.equal(await copyMissing(from, to), 2);
  await writeFile(join(to, 'b.pdf'), 'cut');
  assert.equal(await copyMissing(from, to), 1);
  assert.equal(await readFile(join(to, 'b.pdf'), 'utf8'), 'second');
  assert.deepEqual((await readdir(to)).sort(), ['a.pdf', 'b.pdf']);
}));

test('names the files that are gone or have another size', () => withFolder(async folder => {
  await writeFile(join(folder, 'a.pdf'), '12345');
  await writeFile(join(folder, 'b.pdf'), '1');
  assert.deepEqual(await findBrokenFiles([['a.pdf', '5', 'Một.pdf'], ['b.pdf', '5', 'Hai.pdf'], ['c.pdf', '5', 'Ba.pdf']], folder), ['Hai.pdf', 'Ba.pdf']);
}));

test('a backup that stopped half way is not listed', () => withFolder(async folder => {
  for (const name of [nameBackup(today), 'chua-xong_2032-01-14_020000', 'files']) await copyMissing(folder, join(folder, name));
  assert.deepEqual(await listBackups(folder), ['2032-01-15_020000']);
}));

test('a missing setting is named', () => {
  assert.throws(() => readSetting('FMS_BACKUP_FOLDER', { FMS_BACKUP_FOLDER: ' ' }), /FMS_BACKUP_FOLDER/);
});
