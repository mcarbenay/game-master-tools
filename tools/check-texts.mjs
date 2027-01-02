// Checks that every French text written in the code has its translation, and that no translation is left over.
// The texts are written t`…` in the interfaces, and Texts.Say($"…") in the servers.
import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('..', import.meta.url));
const parts = [
  { code: 'ui/src', translations: 'ui/src/i18n/en.ts' },
  { code: 'atelier/ui/src', translations: 'atelier/ui/src/i18n/en.ts' },
  { code: 'server/GameMaster.Server', translations: 'server/GameMaster.Server/Texts.cs' },
  { code: 'atelier/server/Viginti.Rules', translations: 'atelier/server/Viginti.Rules/Texts.cs' },
  { code: 'atelier/server/Atelier.Server', translations: 'atelier/server/Atelier.Server/Texts.cs' },
];

const files = (folder, extension) =>
  readdirSync(join(root, folder), { withFileTypes: true }).flatMap((entry) => {
    const path = `${folder}/${entry.name}`;
    if (entry.isDirectory()) return ['bin', 'obj', 'i18n'].includes(entry.name) ? [] : files(path, extension);
    return extension.test(entry.name) && !/\.test\./.test(entry.name) ? [path] : [];
  });

/** Reads a text from its first character, and numbers its values: a value may itself hold texts, so braces are counted. */
function keyFrom(source, start, end, opening) {
  let key = '';
  let values = 0;
  for (let i = start; i < source.length; i++) {
    if (source.startsWith(end, i)) return key;
    if (source[i] === '\\') key += source[++i];
    else if (source.startsWith(opening, i)) {
      key += `{${values++}}`;
      for (let depth = 0; ; i++) {
        if (source[i] === '{') depth++;
        if (source[i] === '}' && --depth === 0) break;
      }
    } else key += source[i];
  }
  throw new Error('Texte sans fin.');
}

const keysIn = (source, isServer) =>
  [...source.matchAll(isServer ? /Texts\.Say\(\$"/g : /(?<![\w$])t`/g)].map((match) =>
    keyFrom(source, match.index + match[0].length, isServer ? '"' : '`', isServer ? '{' : '${'),
  );

let problems = 0;
for (const { code, translations } of parts) {
  const isServer = translations.endsWith('.cs');
  const used = new Map(
    files(code, isServer ? /\.cs$/ : /\.tsx?$/)
      .filter((path) => path !== translations)
      .flatMap((path) => keysIn(readFileSync(join(root, path), 'utf8'), isServer).map((key) => [key, path])),
  );
  const list = readFileSync(join(root, translations), 'utf8');
  const literal = isServer ? /^\s*\[("(?:[^"\\]|\\.)*")\] =/gm : /^\s*("(?:[^"\\]|\\.)*"):/gm;
  const known = new Set([...list.matchAll(literal)].map((match) => JSON.parse(match[1])));
  if (process.argv[2] === '--list') console.log(translations, JSON.stringify([...used.keys()].filter((key) => !known.has(key)), null, 0));
  for (const [key, path] of used) {
    if (known.has(key)) continue;
    problems++;
    console.error(`${path} : pas traduit dans ${translations} : ${key}`);
  }
  for (const key of known) {
    if (used.has(key)) continue;
    problems++;
    console.error(`${translations} : ne sert plus : ${key}`);
  }
}
if (problems > 0) process.exit(1);
console.log('Tous les textes sont traduits.');
