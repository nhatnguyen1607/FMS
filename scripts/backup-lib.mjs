import { spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { createReadStream } from 'node:fs';
import { copyFile, mkdir, readdir, rename, rm, stat } from 'node:fs/promises';
import { join } from 'node:path';

/** A finished backup of the database. One that stopped half way keeps another name and is never used. */
const backupName = /^\d{4}-\d{2}-\d{2}_\d{6}$/;
export const unfinishedPrefix = 'chua-xong_';
export const dumpName = 'database.dump';
export const filesFolder = 'files';
export const keysFolder = 'session-keys';

export class Refused extends Error {}

export function readSetting(name, environment = process.env) {
  const value = environment[name]?.trim();
  if (!value) throw new Refused(`Chưa đặt biến môi trường ${name}. Xem deploy/README.md.`);
  return value;
}

/** The clock of the server, so that people find a backup by the time they remember. */
export function nameBackup(at) {
  const two = number => String(number).padStart(2, '0');
  return `${at.getFullYear()}-${two(at.getMonth() + 1)}-${two(at.getDate())}_${two(at.getHours())}${two(at.getMinutes())}${two(at.getSeconds())}`;
}

export async function listBackups(folder) {
  return (await readdir(folder, { withFileTypes: true }))
    .filter(entry => entry.isDirectory() && backupName.test(entry.name)).map(entry => entry.name).sort();
}

/**
 * Keeps every backup of the last days and the first one of every month after that. The newest one always stays, so a
 * server whose clock is wrong or whose backups stopped does not lose the last one.
 */
export function findExpired(names, today, { days, years }) {
  const daily = nameBackup(new Date(today.getFullYear(), today.getMonth(), today.getDate() - days));
  const monthly = nameBackup(new Date(today.getFullYear() - years, today.getMonth(), today.getDate()));
  const sorted = [...names].sort();
  const firstOfMonth = new Map();
  for (const name of sorted) if (!firstOfMonth.has(name.slice(0, 7))) firstOfMonth.set(name.slice(0, 7), name);
  return sorted.slice(0, -1).filter(name => name < daily && (name < monthly || firstOfMonth.get(name.slice(0, 7)) !== name));
}

/** Uploaded files never change and have a name of their own, so one copy of each is enough for all backups. Returns how many are new. */
export async function copyMissing(from, to) {
  await mkdir(to, { recursive: true });
  let copied = 0;
  for (const entry of await readdir(from, { withFileTypes: true })) {
    if (!entry.isFile()) continue;
    const source = join(from, entry.name);
    const target = join(to, entry.name);
    const saved = await stat(target).catch(() => null);
    if (saved?.size === (await stat(source)).size) continue;
    // A copy that stops half way must not look like the file.
    await copyFile(source, `${target}.tmp`);
    await rename(`${target}.tmp`, target);
    copied++;
  }
  return copied;
}

export async function hashFile(path) {
  const hash = createHash('sha256');
  for await (const part of createReadStream(path)) hash.update(part);
  return hash.digest('hex');
}

/** Runs a tool of PostgreSQL. It reads the server, the account and the password from PGHOST, PGUSER, PGPASSWORD and so on. */
export function runTool(name, args) {
  const folder = process.env.FMS_PG_BIN?.trim();
  const result = spawnSync(folder ? join(folder, name) : name, args,
    { encoding: 'utf8', maxBuffer: 256 * 1024 * 1024, env: { ...process.env, PGCLIENTENCODING: 'UTF8' } });
  if (result.error?.code === 'ENOENT')
    throw new Refused(`Không tìm thấy lệnh ${name}. Hãy cài công cụ PostgreSQL 16 và đặt FMS_PG_BIN là thư mục chứa lệnh này.`);
  if (result.error) throw result.error;
  if (result.status !== 0) throw new Refused(`Lệnh ${name} báo lỗi:\n${result.stderr.trim()}`);
  return result.stdout;
}

export function readRows(database, sql) {
  const text = runTool('psql', ['--no-psqlrc', '--tuples-only', '--no-align', '--field-separator=\t', '--set=ON_ERROR_STOP=1', '--dbname', database, '--command', sql]);
  return text.split(/\r?\n/).filter(Boolean).map(line => line.split('\t'));
}

/** The files that the database names but the folder lacks or holds in another size. */
export async function findBrokenFiles(rows, folder) {
  const broken = [];
  for (const [key, size, name] of rows) {
    const saved = await stat(join(folder, key)).catch(() => null);
    if (saved?.size !== Number(size)) broken.push(name);
  }
  return broken;
}

export const storedFiles = "SELECT storage_key,size_bytes,translate(file_name,E'\\t\\n\\r','   ') FROM files ORDER BY created_at";

export const removeFolder = path => rm(path, { recursive: true, force: true });

/** Shows what a person can act on. Anything unexpected keeps its trace. */
export async function run(work) {
  try {
    await work();
  } catch (error) {
    console.error(error instanceof Refused ? `LỖI: ${error.message}` : error);
    process.exitCode = 1;
  }
}
