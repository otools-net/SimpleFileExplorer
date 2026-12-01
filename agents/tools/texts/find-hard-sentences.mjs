// Lists the sentences of the user texts that show a mechanical sign of being hard to read. See README.md.
import { readFileSync, readdirSync, statSync } from 'node:fs';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import nlp from 'compromise';
import { toString as mdastText } from 'mdast-util-to-string';
import { toString as nlcstText } from 'nlcst-to-string';
import { ParseEnglish } from 'parse-english';
import remarkGfm from 'remark-gfm';
import remarkParse from 'remark-parse';
import { unified } from 'unified';
import { visit } from 'unist-util-visit';

const ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '../../..');
const XLF = 'src/Sfe.Web/src/locale/messages.xlf';
const SIGNS = {
    long: 'more words than the limit',
    chain: 'two or more colons or semicolons',
    aside: 'brackets in the middle of the sentence',
    'no-verb': 'no verb found',
    'that?': 'a "that", "which" or "who" may be missing',
};

const options = readOptions(process.argv.slice(2));
const english = new ParseEnglish();
const markdown = unified().use(remarkParse).use(remarkGfm);

main();

function main() {
    const files = options.files.length > 0 ? options.files : defaultFiles();
    const reports = files.map(file => report(file));
    if (options.list || options.files.length > 0) {
        reports.forEach(printSentences);
    }
    printCounts(reports);
}

function readOptions(args) {
    const result = { files: [], words: 30, list: false };
    for (let i = 0; i < args.length; i++) {
        if (args[i] === '--words') {
            result.words = Number(args[++i]);
        } else if (args[i] === '--list') {
            result.list = true;
        } else {
            result.files.push(args[i]);
        }
    }
    return result;
}

function defaultFiles() {
    return [...markdownFiles(join(ROOT, 'docs')), join(ROOT, XLF)];
}

function markdownFiles(folder) {
    return readdirSync(folder).flatMap(name => {
        const path = join(folder, name);
        if (statSync(path).isDirectory()) {
            return markdownFiles(path);
        }
        return name.endsWith('.md') ? [path] : [];
    });
}

/** The sentences of one file with the signs found in each. */
function report(file) {
    const path = resolve(file);
    const content = readFileSync(path, 'utf8');
    const blocks = path.endsWith('.xlf') ? xlfBlocks(content) : markdownBlocks(content);
    const sentences = blocks.flatMap(block => sentencesOf(block));
    const hard = sentences.filter(sentence => sentence.signs.length > 0);
    return { name: relative(ROOT, path).replaceAll('\\', '/'), sentences: sentences.length, hard };
}

/** Paragraphs and table cells of a Markdown file: their text without markup, code spans kept as one word. */
function markdownBlocks(content) {
    const blocks = [];
    visit(markdown.parse(content), ['paragraph', 'tableCell'], node => {
        const text = mdastText(replaceCode(node), { includeImageAlt: false });
        blocks.push({ text, line: node.position.start.line, whole: node.type === 'paragraph' });
    });
    return blocks;
}

/** A copy of the node whose code spans are the word "code": keys and commands are not prose. */
function replaceCode(node) {
    if (node.type === 'inlineCode') {
        return { type: 'text', value: 'code' };
    }
    return node.children ? { ...node, children: node.children.map(replaceCode) } : node;
}

/** The English texts of the translation source file, placeholders taken out. */
function xlfBlocks(content) {
    const blocks = [];
    const lines = content.split('\n');
    lines.forEach((line, index) => {
        const match = /<source>(.*)<\/source>/.exec(line);
        if (match) {
            blocks.push({ text: plainXml(match[1]), line: index + 1, whole: true });
        }
    });
    return blocks;
}

function plainXml(text) {
    return text
        .replace(/<[^>]+>/g, ' value ')
        .replace(/&apos;/g, '\'')
        .replace(/&quot;/g, '"')
        .replace(/&lt;/g, '<')
        .replace(/&gt;/g, '>')
        .replace(/&amp;/g, '&')
        .replace(/\s+/g, ' ')
        .trim();
}

function sentencesOf(block) {
    const found = [];
    visit(english.parse(block.text), 'SentenceNode', node => {
        const text = nlcstText(node).replace(/\s+/g, ' ').trim();
        const words = node.children.filter(child => child.type === 'WordNode').length;
        if (words > 0) {
            found.push({ text, line: block.line, words, signs: signsOf(text, words, block.whole) });
        }
    });
    return found;
}

function signsOf(text, words, whole) {
    const signs = [];
    if (words > options.words) {
        signs.push('long');
    }
    if ((text.match(/[:;](?=\s)/g) ?? []).length >= 2) {
        signs.push('chain');
    }
    if (hasAside(text)) {
        signs.push('aside');
    }
    // Labels, buttons and table cells are phrases: only a text written as a sentence must have a verb.
    if (whole && words >= 4 && /[.!?]$/.test(text) && !nlp(text).has('#Verb')) {
        signs.push('no-verb');
    }
    if (mayLackThat(text)) {
        signs.push('that?');
    }
    return signs;
}

/** Brackets holding three words or more, followed by three words or more of the same sentence. */
function hasAside(text) {
    const match = /\(([^()]*)\)(.*)$/.exec(text);
    return match !== null && countWords(match[1]) >= 3 && countWords(match[2]) >= 3;
}

function countWords(text) {
    return (text.match(/[\p{L}\p{N}]+/gu) ?? []).length;
}

/** A noun directly followed by the subject and verb of another clause: "every link an account gave". */
function mayLackThat(text) {
    const doc = nlp(text);
    return doc.has('#Noun (#Determiner|#Possessive) #Adjective? #Noun #Adverb? #PastTense')
        || doc.has('#Noun (you|we|they|i) #Adverb? #Verb');
}

function printSentences(fileReport) {
    for (const sentence of fileReport.hard) {
        console.log(`${fileReport.name}:${sentence.line} [${sentence.signs.join(', ')}] (${sentence.words} words)`);
        console.log(`  ${sentence.text}`);
    }
}

function printCounts(reports) {
    const rows = [...reports].sort((a, b) => b.hard.length - a.hard.length);
    console.log('');
    console.log('listed  sentences  file');
    for (const row of rows) {
        console.log(`${String(row.hard.length).padStart(6)}  ${String(row.sentences).padStart(9)}  ${row.name}`);
    }
    const listed = rows.reduce((sum, row) => sum + row.hard.length, 0);
    const all = rows.reduce((sum, row) => sum + row.sentences, 0);
    console.log(`${String(listed).padStart(6)}  ${String(all).padStart(9)}  total`);
    console.log('');
    for (const [sign, meaning] of Object.entries(SIGNS)) {
        const count = rows.reduce((sum, row) => sum + row.hard.filter(s => s.signs.includes(sign)).length, 0);
        console.log(`${String(count).padStart(6)}  ${sign}: ${meaning}`);
    }
}
