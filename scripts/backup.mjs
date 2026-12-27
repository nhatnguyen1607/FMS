// Saves the database, the uploaded files and the session keys. Run it every night and before every upgrade. See deploy/README.md.
import { cp, mkdir, readdir, readFile, rename, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import { copyMissing, dumpName, filesFolder, findBrokenFiles, findExpired, hashFile, keysFolder, listBackups, nameBackup, readRows, readSetting, removeFolder, Refused, run, runTool, storedFiles, unfinishedPrefix } from './backup-lib.mjs';

const keep = { days: 30, years: 5 };

await run(async () => {
  const [database, uploads, target] = ['PGDATABASE', 'FMS_FILES_FOLDER', 'FMS_BACKUP_FOLDER'].map(name => readSetting(name));
  const keys = process.env.FMS_KEYS_FOLDER?.trim();
  await mkdir(join(target, filesFolder), { recursive: true });
  for (const name of await readdir(target)) if (name.startsWith(unfinishedPrefix)) await removeFolder(join(target, name));

  const name = nameBackup(new Date());
  const unfinished = join(target, unfinishedPrefix + name);
  await mkdir(unfinished);
  const dump = join(unfinished, dumpName);
  // The database goes first: every file it names is then already in the folder. Uploads after this line belong to the next backup.
  const files = readRows(database, storedFiles);
  runTool('pg_dump', ['--format=custom', '--no-owner', '--no-privileges', '--file', dump, '--dbname', database]);
  runTool('pg_restore', ['--list', dump]);
  const copied = await copyMissing(uploads, join(target, filesFolder));
  if (keys) await cp(keys, join(unfinished, keysFolder), { recursive: true });
  await writeFile(join(unfinished, 'sha256.txt'), await hashFile(dump));
  await rename(unfinished, join(target, name));

  const saved = await listBackups(target);
  if (!saved.includes(name) || await readFile(join(target, name, 'sha256.txt'), 'utf8') !== await hashFile(join(target, name, dumpName)))
    throw new Refused(`Bản sao lưu ${name} không đọc lại được. Hãy kiểm tra ổ đĩa rồi chạy lại.`);
  for (const old of findExpired(saved, new Date(), keep)) await removeFolder(join(target, old));

  const broken = await findBrokenFiles(files, join(target, filesFolder));
  if (broken.length > 0)
    throw new Refused(`Đã lưu bản ${name}, nhưng ${broken.length} tệp tải lên không có trong ${uploads}: ${broken.slice(0, 5).join(', ')}.`);
  console.log(`Đã sao lưu vào ${join(target, name)}. Có ${copied} tệp tải lên mới.`);
});
