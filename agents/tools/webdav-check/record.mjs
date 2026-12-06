// Records what a WebDAV client sends to SFE's network drive: a proxy in front of a running SFE that writes each
// request (method, path below the space, the WebDAV headers, an XML body) and SFE's status into a JSON file.
//   node agents/tools/webdav-check/record.mjs <listen port> <SFE's address, http://localhost:5791> <out.json>
// The Host header is passed as the client sent it: SFE compares it with Destination and If tags.
// Never writes the Authorization header nor a file's content (only its length). Stops on SIGTERM / SIGINT, writing
// the file each time a request ends. See README.md ("Recorded client sequences").
import http from 'node:http';
import { writeFileSync } from 'node:fs';

const [listen, target, out] = process.argv.slice(2);
if (!listen || !target || !out) {
    console.error('usage: node record.mjs <listen port> <target address> <out.json>');
    process.exit(2);
}
const kept = ['depth', 'destination', 'overwrite', 'if', 'lock-token', 'timeout', 'content-type', 'if-match',
    'if-none-match', 'x-oc-mtime', 'translate', 'user-agent'];
const records = [];
const targetUrl = new URL(target);

// The path below /dav/<slug>/, so that a recording replays in any space; the slug becomes {space}.
const pathOf = url => url.replace(/^\/dav\/[^/]+/, '/dav/{space}');

const server = http.createServer((request, response) => {
    const chunks = [];
    request.on('data', chunk => chunks.push(chunk));
    request.on('end', () => {
        const body = Buffer.concat(chunks);
        const headers = {};
        for (const name of kept) {
            if (request.headers[name] !== undefined) headers[name] = String(request.headers[name]);
        }
        if (headers.destination) headers.destination = pathOf(new URL(headers.destination, target).pathname);
        if (headers.if) headers.if = headers.if.replace(/<https?:\/\/[^/>]+(\/dav\/[^/>]+)/g, (_, p) => `<${pathOf(p)}`);
        const xml = /xml/.test(request.headers['content-type'] ?? '') || body.subarray(0, 5).toString() === '<?xml';
        const record = { method: request.method, path: pathOf(request.url), headers };
        if (body.length > 0) record[xml ? 'body' : 'bodyLength'] = xml ? body.toString('utf8') : body.length;
        const forward = http.request(
            { host: targetUrl.hostname, port: targetUrl.port, method: request.method, path: request.url,
              headers: request.headers },
            answer => {
                record.status = answer.statusCode;
                if (answer.headers['lock-token']) record.lockToken = answer.headers['lock-token'];
                records.push(record);
                writeFileSync(out, JSON.stringify(records, null, 2) + '\n');
                response.writeHead(answer.statusCode, answer.headers);
                answer.pipe(response);
            });
        forward.on('error', error => { response.writeHead(502); response.end(String(error)); });
        forward.end(body);
    });
});
server.listen(Number(listen), '127.0.0.1', () => console.log(`recording on ${listen} → ${target} into ${out}`));
for (const signal of ['SIGTERM', 'SIGINT']) process.on(signal, () => server.close(() => process.exit(0)));
