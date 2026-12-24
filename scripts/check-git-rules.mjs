// Usage: node scripts/check-git-rules.mjs message <file> | branch <name> | staged | commits <base> <head> | pull-request
import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { checkAddedContent, checkBranch, checkIdentity, checkMessage, checkPullRequest } from './git-rules.mjs';

const git = (...args) => execFileSync('git', ['-c', 'core.quotePath=false', ...args], { encoding: 'utf8', maxBuffer: 256 * 1024 * 1024 });
const diff = (...args) => git('diff', '--no-color', '--no-ext-diff', '--no-renames', '--diff-filter=d', '--src-prefix=a/', '--dst-prefix=b/', '-U0', ...args);

function readMessageFile(path) {
  const [message] = readFileSync(path, 'utf8').split(/^# -+ >8 -+$/m);
  return message.replace(/^#.*$/gm, '');
}

function checkCommits(base, head) {
  const records = git('log', '--format=%h%x00%an <%ae>%x00%cn <%ce>%x00%B%x01', `${base}..${head}`).split('\x01').map(text => text.trim()).filter(Boolean);
  const errors = records.flatMap(record => {
    const [hash, author, committer, message] = record.split('\0');
    return [...checkIdentity(`${author} ${committer}`), ...checkMessage(message)].map(error => `${hash}: ${error}`);
  });
  console.log(`Checked ${records.length} commit(s).`);
  return [...errors, ...checkAddedContent(diff(`${base}...${head}`))];
}

const commands = {
  message: ([file]) => checkMessage(readMessageFile(file)),
  branch: ([name]) => checkBranch(name),
  staged: () => [
    ...checkIdentity(`${git('var', 'GIT_AUTHOR_IDENT')} ${git('var', 'GIT_COMMITTER_IDENT')}`),
    ...checkAddedContent(diff('--cached')),
  ],
  commits: ([base, head]) => checkCommits(base, head),
  'pull-request': () => checkPullRequest({
    title: process.env.PR_TITLE ?? '', body: process.env.PR_BODY ?? '', branch: process.env.PR_BRANCH ?? '',
  }),
};

const [command, ...args] = process.argv.slice(2);
if (!Object.hasOwn(commands, command ?? '')) throw new Error(`Unknown command: ${command}`);
const errors = commands[command](args);
for (const error of errors) console.error(`✗ ${error}`);
process.exitCode = errors.length > 0 ? 1 : 0;
