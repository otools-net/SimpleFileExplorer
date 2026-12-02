#!/usr/bin/env node
// Lists the missing doc comments (CS1591) and incomplete <param> lists (CS1573) of a .NET project, by folder or for
// one folder's files and members.
//
//   node agents/tools/readability/doc-warnings.mjs [--project src/Sfe.Core] [--folder Data/Entities/Access] [--tree]
//
// Without --folder: the count per folder, most first. With --folder: each warning of that folder (file, line,
// member); with --tree, its sub-folders' too. The build goes to a temp folder, so it can run beside a test run in the same checkout.
import { execFileSync } from "node:child_process";
import { mkdtempSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve, sep } from "node:path";

const args = process.argv.slice(2);
const option = (name, fallback) => {
  const at = args.indexOf(name);
  return at >= 0 ? args[at + 1] : fallback;
};
const project = resolve(option("--project", "src/Sfe.Core"));
const folder = option("--folder", null)?.replaceAll("/", sep);
// --tree: the folder's sub-folders too (--folder . --tree: every warning of the project).
const tree = args.includes("--tree");
const name = project.split(sep).at(-1);

const work = mkdtempSync(join(tmpdir(), "sfe-doc-"));
let output;
try {
  output = execFileSync(
    "dotnet",
    [
      "build",
      join(project, `${name}.csproj`),
      "--no-incremental",
      "-p:GenerateDocumentationFile=true",
      "-p:SfeSkipWebClient=true",
      `-p:IntermediateOutputPath=${join(work, "obj")}${sep}`,
      "-o",
      join(work, "bin"),
    ],
    { encoding: "utf8", maxBuffer: 256 * 1024 * 1024 },
  );
} catch (error) {
  output = error.stdout ?? "";
  if (!/warning CS15/.test(output)) {
    console.error(output);
    process.exit(1);
  }
} finally {
  rmSync(work, { recursive: true, force: true });
}

const warnings = new Map();
for (const line of output.split(/\r?\n/)) {
  const match = /^(.+?\.cs)\((\d+),\d+\): warning (CS1591|CS1573): (.*?) \[/.exec(line.trim());
  if (!match || !match[1].toLowerCase().startsWith(project.toLowerCase())) continue;
  const file = match[1].slice(project.length + 1);
  warnings.set(`${file}:${match[2]}:${match[4]}`, { file, line: Number(match[2]), code: match[3], text: match[4] });
}

const all = [...warnings.values()];
if (folder) {
  const chosen = all
    .filter((w) => {
      const own = w.file.includes(sep) ? w.file.slice(0, w.file.lastIndexOf(sep)) : ".";
      return own === folder || (tree && (folder === "." || own.startsWith(folder + sep)));
    })
    .sort((a, b) => a.file.localeCompare(b.file) || a.line - b.line);
  for (const w of chosen) console.log(`${w.file}:${w.line} ${w.code} ${w.text}`);
  console.log(`${chosen.length} in ${folder}`);
} else {
  const counts = new Map();
  for (const w of all) {
    const key = w.file.includes(sep) ? w.file.slice(0, w.file.lastIndexOf(sep)) : ".";
    counts.set(key, (counts.get(key) ?? 0) + 1);
  }
  for (const [key, count] of [...counts].sort((a, b) => b[1] - a[1])) console.log(`${count}\t${key}`);
  console.log(`${all.length} in ${name}`);
}
