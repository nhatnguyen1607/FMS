// Puts a backup into a new, empty database and an own folder of files, then checks them. It never touches the running FMS. See deploy/README.md.
import { readFile } from 'node:fs/promises';
import { dirname, join, resolve } from 'node:path';
import { copyMissing, dumpName, filesFolder, findBrokenFiles, hashFile, readRows, Refused, run, runTool, storedFiles } from './backup-lib.mjs';

const usage = 'Cách dùng: node scripts/restore.mjs <thư mục bản sao lưu> <cơ sở dữ liệu mới, còn trống> <thư mục tệp mới>';

await run(async () => {
  const [backup, database, uploads] = process.argv.slice(2);
  if (!backup || !database || !uploads) throw new Refused(usage);
  const dump = join(backup, dumpName);
  const expected = await readFile(join(backup, 'sha256.txt'), 'utf8').catch(() => {
    throw new Refused(`${backup} không phải một bản sao lưu đã hoàn tất.`);
  });
  if (expected.trim() !== await hashFile(dump)) throw new Refused('Tệp cơ sở dữ liệu trong bản sao lưu đã bị đổi hoặc hỏng.');

  const [[tables]] = readRows(database, "SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE c.relkind='r' AND n.nspname NOT IN ('pg_catalog','information_schema')");
  if (tables !== '0') throw new Refused(`Cơ sở dữ liệu ${database} đang có dữ liệu. Hãy tạo một cơ sở dữ liệu mới để không ghi đè.`);

  runTool('pg_restore', ['--no-owner', '--no-privileges', '--exit-on-error', '--single-transaction', '--dbname', database, dump]);
  await copyMissing(join(dirname(resolve(backup)), filesFolder), uploads);

  const files = readRows(database, storedFiles);
  const broken = await findBrokenFiles(files, uploads);
  if (broken.length > 0) throw new Refused(`Đã khôi phục cơ sở dữ liệu nhưng thiếu ${broken.length} tệp: ${broken.slice(0, 5).join(', ')}.`);
  const [[people, entries, latest]] = readRows(database, "SELECT (SELECT count(*) FROM users),(SELECT count(*) FROM audit_logs),(SELECT to_char(max(created_at) AT TIME ZONE 'Asia/Ho_Chi_Minh','DD/MM/YYYY HH24:MI') FROM audit_logs)");
  console.log(`Khôi phục xong và đã kiểm tra: ${people} người dùng, ${entries} dòng lịch sử (mới nhất ${latest || 'không có'}), ${files.length} tệp tải lên.`);
});
