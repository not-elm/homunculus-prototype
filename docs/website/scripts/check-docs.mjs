// Checks what `docusaurus build` does not check:
// - both languages have the same pages, with the same headings in the same order
// - links from the docs and the READMEs into this repository point to something that exists

import {existsSync, readFileSync, readdirSync, statSync} from "node:fs";
import {dirname, join, relative, resolve, sep} from "node:path";
import {fileURLToPath} from "node:url";

const site = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const repository = resolve(site, "../..");
const english = join(site, "docs");
const japanese = join(site, "i18n/ja/docusaurus-plugin-content-docs/current");
const readmes = ["README.md", "README.ja.md"].map((name) => join(repository, name));

const problems = [];

function listPages(root) {
  return readdirSync(root, {recursive: true})
    .map((path) => path.split(sep).join("/"))
    .filter((path) => /\.mdx?$/.test(path))
    .sort();
}

function withoutCode(text) {
  return text.replace(/^```[\s\S]*?^```/gm, "");
}

/** The IDs Docusaurus gives to the headings: the explicit {#id}, or one made from the text. */
function headingIds(text) {
  return [...withoutCode(text).matchAll(/^(#{2,6}) (.+)$/gm)].map(([, level, title]) => {
    const explicit = title.match(/\{#([^}]+)\}\s*$/);
    const id = explicit
      ? explicit[1]
      : title.trim().toLowerCase().replace(/[^\p{L}\p{N}\s_-]/gu, "").replace(/\s/g, "-");
    return `${level} ${id}`;
  });
}

function comparePages() {
  const pages = {en: listPages(english), ja: listPages(japanese)};
  for (const page of pages.en.filter((page) => !pages.ja.includes(page))) problems.push(`${page}: no Japanese page`);
  for (const page of pages.ja.filter((page) => !pages.en.includes(page))) problems.push(`${page}: no English page`);

  const shared = pages.en.filter((page) => pages.ja.includes(page));
  for (const page of shared) {
    const [en, ja] = [english, japanese].map((root) => headingIds(readFileSync(join(root, page), "utf8")));
    const at = Array.from({length: Math.max(en.length, ja.length)}).findIndex((_, index) => en[index] !== ja[index]);
    if (at >= 0) problems.push(`${page}: headings differ: "${en[at] ?? "(none)"}" (en), "${ja[at] ?? "(none)"}" (ja)`);
  }
  return shared.length;
}

function checkRepositoryLinks() {
  const files = [english, japanese].flatMap((root) => listPages(root).map((page) => join(root, page))).concat(readmes);
  let count = 0;
  for (const file of files) {
    const text = readFileSync(file, "utf8");
    const links = [...text.matchAll(/https:\/\/github\.com\/not-elm\/homunculus-prototype\/(blob|tree)\/main\/([^)\s#]+)/g)];
    for (const [link, kind, path] of links) {
      count++;
      const target = join(repository, decodeURIComponent(path));
      const isRight = existsSync(target) && statSync(target).isDirectory() === (kind === "tree");
      if (!isRight) problems.push(`${relative(repository, file)}: nothing at ${link}`);
    }
  }
  return count;
}

function checkRelativeReadmeLinks() {
  for (const readme of readmes) {
    const links = [...withoutCode(readFileSync(readme, "utf8")).matchAll(/\]\((?!https?:|#|mailto:)([^)#\s]+)/g)];
    for (const [, path] of links) {
      if (!existsSync(join(repository, path))) problems.push(`${relative(repository, readme)}: nothing at ${path}`);
    }
  }
}

const pageCount = comparePages();
const linkCount = checkRepositoryLinks();
checkRelativeReadmeLinks();

if (problems.length > 0) {
  console.error(problems.join("\n"));
  process.exit(1);
}
console.log(`${pageCount} pages in both languages, ${linkCount} links into the repository: OK`);
