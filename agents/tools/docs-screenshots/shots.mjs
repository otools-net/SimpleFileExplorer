// Documentation screenshots: node shots.mjs [scene...]
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { closeAll, launch, sleep } from './cdp.mjs';
import { libraryPattern } from './library-path.mjs';
import { datePhotos } from './photo-dates.mjs';
import { writeZip } from './make-zip.mjs';
import { officeSamples } from '../samples/make-office.mjs';
import { epsWithThumbnail, illustratorWithThumbnail, rgbPhotoshop } from '../samples/make-design.mjs';

const BASE = process.env.SFE_URL ?? 'http://localhost:5093/';
const OUT = fileURLToPath(new URL('../../../docs/images/', import.meta.url));
const enc = encodeURIComponent;

async function session({ user = 'admin', password = 'admin-password-1', ...opts } = {}) {
    const b = await launch({ width: 1280, height: 800, ...opts });
    await b.goto(BASE + 'login', 1500);
    if (user) await b.eval(`fetch('api/v1/session/login', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: JSON.stringify({ userName: '${user}', password: '${password}', remember: true }) }).then(r => r.status)`);
    b.open = async (url, wait = 3500) => {
        await b.goto(BASE + url, wait);
        await b.eval(`document.querySelector('button[title^="Hide this panel"]')?.click(); 1`);
        await sleep(300);
    };
    b.clickText = async (selector, text) => {
        const ok = await b.eval(`(() => { const el = [...document.querySelectorAll(${JSON.stringify(selector)})].find(e => e.textContent.trim().includes(${JSON.stringify(text)})); if (!el) return false; el.click(); return true; })()`);
        if (ok) {
            await sleep(800);
            return;
        }
        // What there is instead, for the failure: the scene usually needs another text.
        const found = await b.eval(`[...document.querySelectorAll(${JSON.stringify(selector)})].map(e => e.textContent.trim()).slice(0, 20)`);
        throw new Error(`no ${selector} with ${text}; there: ${JSON.stringify(found)}`);
    };
    b.clickTitle = async title => { await b.click(`[title^="${title}"]`); await sleep(800); };
    // Menus name their entries (`data-entry`): the selection bar's ⋯, the search box's options, the sort button.
    b.entry = async id => { await b.click(`[data-entry="${id}"]`); await sleep(800); };
    b.selectionMore = async id => { await b.click('.selection-more'); await sleep(400); await b.entry(id); };
    b.searchOption = async id => { await b.click('.search-options-button'); await sleep(400); await b.entry(id); };
    b.folderMenu = async id => { await b.click('section.location .location-more'); await sleep(400); await b.entry(id); };
    b.keepOrder = async () => { await b.click('section.location .sort-button'); await sleep(400); await b.entry('keepOrder'); };
    return b;
}

/**
 * The operations panel asking about a name clash: a photo copied into Inbox twice (the second copy waits for the
 * answer), the page opened again to follow it, Skip; then the copy is deleted so that the library stays as it was.
 */
async function operations() {
    const b = await session();
    const post = (url, body) => `fetch('${url}', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: JSON.stringify(${JSON.stringify(body)}) }).then(r => r.status)`;
    const copy = { kind: 'copy', paths: ['Photos/Sunrise.jpg'], target: 'Inbox' };
    await b.open('?path=Inbox');
    await b.eval(post('api/v1/files/jobs', copy));
    await sleep(1500);
    await b.eval(post('api/v1/files/jobs', copy));
    await b.open('?path=Inbox', 3000);
    await b.shot(OUT + 'operations-panel.png');
    await b.clickTitle('Leave this one out');
    await sleep(1000);
    await b.eval(post('api/v1/files/delete', { paths: ['Inbox/Sunrise.jpg'], permanent: true }));
    await b.close();
}

/** Replaces this machine's scratch library path with a neutral one, in text and inputs. */
async function mask(b) {
    await b.eval(`(() => {
        const re = new RegExp(${JSON.stringify(libraryPattern(process.env.SFE_LIBRARY))}, 'gi');
        const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
        for (let n; (n = walker.nextNode());) n.nodeValue = n.nodeValue.replace(re, 'D:\\\\Media');
        for (const i of document.querySelectorAll('input, textarea')) i.value = i.value.replace(re, 'D:\\\\Media');
        // The Logs page: the app's own folder (content root) on this machine.
        const app = /[A-Z]:[\\\\/][^\\s"']*?[\\\\/]src[\\\\/]Sfe\\.Api/gi;
        for (const e of document.querySelectorAll('.log-message, .log-entry-details')) e.textContent = e.textContent.replace(app, 'C:\\\\Program Files\\\\SFE');
        // System › About: this machine's ffmpeg.
        for (const c of document.querySelectorAll('.system-ffmpeg code')) c.textContent = 'C:\\\\Program Files\\\\ffmpeg\\\\bin\\\\ffmpeg.exe';
        for (const i of document.querySelectorAll('#installation-ffmpeg')) i.value = 'C:\\\\Program Files\\\\ffmpeg\\\\bin\\\\ffmpeg.exe';
        return 1;
    })()`);
}

/** The admin page at a section and sub-page. */
const admin = (section, page) => `admin?section=${section}` + (page ? `&page=${page}` : '');
/** What the scene `dashboard` started (path, position, length) for its Continue card, and forgets after. */
const CONTINUED = [
    ['Videos/Holidays/Beach walk.webm', 15, 40],
    ['Documents/Hut handbook.pdf', 2, 3],
    ['Documents/Hut stories.epub', 35, 100],
];

/** The files the scenes `favourites` and `dashboard` mark as favourites, and take out after. */
const FAVOURITES = ['Photos/2025 Mountains/Blue hour.jpg', 'Photos/2025 Mountains/Valley at noon.jpg', 'Photos/Sunrise.jpg'];
const api = (method, url, data) => `fetch('${url}', { method: '${method}', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: ${data === undefined ? 'undefined' : `JSON.stringify(${JSON.stringify(data)})`} }).then(r => r.status)`;

/**
 * The sample photos given dates taken (`photo-dates.mjs`), then Photos scanned so that the index reads them: the
 * timeline's months and the dashboard's On this day. Done once; a later call finds the dates there.
 */
async function datedPhotos(b) {
    datePhotos(process.env.SFE_LIBRARY);
    await b.eval(api('POST', 'api/v1/scan', { path: 'Photos' }));
    for (let i = 0; i < 100; i++) {
        const state = await b.eval(`fetch('api/v1/scan').then(r => r.json()).then(s => s.state)`);
        if (state !== 'running') break;
        await sleep(300);
    }
}

/**
 * Turns the default space's Files read-only switch on (Local mode signs in administrators only: what another user
 * sees is shown this way); answers what puts it back.
 */
async function filesReadOnly(b) {
    const space = JSON.parse(await b.eval(`fetch('api/v1/tenants', { headers: { 'X-SFE-Request': '1' } }).then(r => r.json()).then(t => JSON.stringify(t.find(x => x.isDefault)))`));
    const catalog = JSON.parse(await b.eval(`fetch('api/v1/access/rights', { headers: { 'X-SFE-Request': '1' } }).then(r => r.json()).then(c => JSON.stringify(c.rights))`));
    const files = catalog.filter(r => r.scope === 'tenant' && r.atFolder === 'write').map(r => r.id);
    const input = off => ({ name: space.name, slug: space.slug, root: space.root, guestAccess: space.guestAccess, disabled: false, disabledRights: off });
    await b.eval(api('PUT', `api/v1/tenants/${space.id}`, input([...new Set([...space.disabledRights, ...files])])));
    return () => b.eval(api('PUT', `api/v1/tenants/${space.id}`, input(space.disabledRights)));
}

/**
 * What a scene played is forgotten (watched-and-resume.md): the next shots open the videos from their start, and the
 * tiles show no progress bar. The viewer is closed first, so that its last report comes before.
 */
async function forgetPlayback(b) {
    await b.key('Escape', 'Escape', 27);
    await sleep(800);
    const paths = ['Holidays/Mountain drive.webm', 'Holidays/Beach walk.webm', 'Timelapses/Sunset timelapse.webm'];
    await b.eval(api('PUT', 'api/v1/me/playback/batch', { paths: paths.map(p => 'Videos/' + p), watched: false }));
}

const scenes = {
    /**
     * The Activity page (activity.md): a folder made in Inbox, two photos copied into it, one renamed; the whole space
     * on a computer, Inbox on a phone. The folder is deleted for good after (its delete stays in the activity).
     */
    async activity() {
        const b = await session();
        await b.open('?path=Inbox');
        const folder = 'Inbox/To sort';
        await b.eval(api('POST', 'api/v1/files/folders', { path: 'Inbox', name: 'To sort' }));
        for (const photo of ['Photos/Sunrise.jpg', 'Photos/2025 Mountains/Blue hour.jpg']) {
            await b.eval(api('POST', 'api/v1/files/jobs', { kind: 'copy', paths: [photo], target: folder }));
            await sleep(2000);
        }
        await b.eval(api('POST', 'api/v1/files/rename', { path: `${folder}/Sunrise.jpg`, name: 'Sunrise at the hut.jpg' }));
        // The activity is written a second after.
        await sleep(2500);
        await b.open('activity', 3000);
        await b.shot(OUT + 'activity.png');
        await b.close();
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('activity?path=Inbox', 3000);
        await phone.shot(OUT + 'phone-activity.png');
        await phone.eval(api('POST', 'api/v1/files/delete', { paths: [folder], permanent: true }));
        await phone.close();
    },
    async login() {
        const b = await session({ user: null });
        await b.goto(BASE + 'login', 2500);
        await b.shot(OUT + 'login-page.png');
        // Account recovery: the code is asked for (and shown in the app's console, app.log), the form waits for it.
        await b.click('a[title^="Recover a server"]');
        await sleep(300);
        await b.eval(`(() => { const i = document.querySelector('#recover-name'); i.value = 'admin'; i.dispatchEvent(new Event('input')); })()`);
        await sleep(200);
        await b.click('button[title^="Show a recovery code"]');
        await sleep(1000);
        await b.shot(OUT + 'login-recover.png');
        await b.close();
    },
    /**
     * The reset of a forgotten password by e-mail: mail turned on for the shot (an SMTP server never reached), a code
     * asked for sam, the form waiting for it; then mail off again.
     */
    async 'login-reset'() {
        const admin1 = await session({ height: 600 });
        const smtp = { 'mail.transport': 'smtp', 'mail.host': 'smtp.example.com', 'mail.fromAddress': 'sfe@example.com' };
        await admin1.eval(api('PATCH', 'api/v1/settings?level=server', { values: smtp }));
        const b = await session({ user: null, height: 900 });
        await b.goto(BASE + 'login', 2500);
        await b.click('a[title^="Reset the password"]');
        await sleep(300);
        await b.eval(`(() => { const i = document.querySelector('#reset-name'); i.value = 'sam'; i.dispatchEvent(new Event('input')); })()`);
        await sleep(200);
        await b.clickText('button', 'Send a code by e-mail');
        await sleep(1000);
        await b.shot(OUT + 'login-reset.png');
        await b.close();
        await admin1.eval(api('PATCH', 'api/v1/settings?level=server', { values: { 'mail.transport': 'none' } }));
        await admin1.close();
    },
    async library() {
        const b = await session();
        // `?path=`: the top of the library; the address alone opens the start page (the dashboard).
        await b.open('?path=');
        await b.shot(OUT + 'library-root.png');
        await b.goto(BASE + '?path=Photos%2F2024%20Beach%20trip', 3000);
        await b.shot(OUT + 'scan-finished.png', { x: 0, y: 0, width: 1280, height: 120 });
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        await b.shot(OUT + 'library-grid.png');
        await b.clickTitle('Show the items as a list');
        await sleep(1500);
        await b.shot(OUT + 'library-list.png');
        await b.clickTitle('Show one item per row');
        await sleep(2000);
        await b.shot(OUT + 'library-single.png');
        await b.clickTitle('Show the items as a grid');
        await b.open('?path=Photos');
        await b.shot(OUT + 'library-folders.png');
        // An order per folder: a folder of photos by date, newest first, kept (then forgotten, for the other scenes).
        await b.open('?path=Photos%2F2024%20Beach%20trip&sort=modified&desc=1');
        await b.keepOrder();
        await sleep(700);
        await b.shot(OUT + 'folder-order.png', { x: 0, y: 0, width: 1280, height: 420 });
        await b.keepOrder();
        await b.close();
    },
    /** The folder filter (folder-filter.md): the beach photos whose name contains "un", "2 of 6 items". */
    async 'folder-filter'() {
        const b = await session();
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        await b.click('section.location .filter-button');
        await b.waitFor('sfe-folder-filter input');
        await b.type('un');
        await sleep(2000);
        await b.shot(OUT + 'folder-filter.png', { x: 0, y: 0, width: 1280, height: 520 });
        await b.close();
    },
    /**
     * The grid's tile size slider and square tiles (tile-size.md, grid-shapes.md), and a rectangle drawn with the
     * mouse over the Mountains photos (rubber-band-selection.md). Both choices are forgotten after, for the other scenes.
     */
    async tiles() {
        const b = await session();
        await b.open('?path=Photos%2F2025%20Mountains');
        await b.click('.view-button'); // the slider is in the top bar's View panel
        const size = value => b.eval(`(() => { const i = document.querySelector('sfe-tile-size.in-panel input'); i.value = '${value}'; i.dispatchEvent(new Event('input', { bubbles: true })); return 1; })()`);
        await size(150);
        await sleep(1500);
        await b.shot(OUT + 'tile-size.png');
        await b.click('sfe-tile-size.in-panel button');
        await size(100);
        await sleep(1500);
        await b.shot(OUT + 'square-tiles.png');
        await b.click('sfe-tile-size.in-panel button');
        await b.click('.view-button');
        await sleep(1000);
        // A rectangle from the gap after the first tile to the middle of the third, the button still held.
        const first = await b.rect('sfe-listing .files > [data-path]');
        const third = await b.rect('sfe-listing .files > [data-path]:nth-child(3)');
        const from = { x: first.x + first.width + 7, y: first.y + 12 };
        const to = { x: third.x + third.width * 0.6, y: third.y + third.height * 0.7 };
        await b.mouse('mouseMoved', from.x, from.y);
        await b.mouse('mousePressed', from.x, from.y);
        for (let i = 1; i <= 8; i++)
            await b.mouse('mouseMoved', from.x + ((to.x - from.x) * i) / 8, from.y + ((to.y - from.y) * i) / 8, { buttons: 1 });
        await sleep(600);
        await b.shot(OUT + 'rubber-band.png');
        await b.mouse('mouseReleased', to.x, to.y);
        await b.eval(`localStorage.removeItem('sfe.tileSize'); localStorage.removeItem('sfe.tileShape'); 1`);
        await b.close();
    },
    /**
     * The dashboard, the start page: Home (the administrator's own choice, forgotten after, as in `homeFolder`), the
     * files (the top's folders), quick links, a saved search, notifications, tag history, storage and uploads, then the
     * administrators' index scan, background tasks and keep alive; on a phone, its cards in one column.
     */
    async dashboard() {
        const b = await session({ height: 840 });
        await b.open('?path=Photos');
        await datedPhotos(b);
        await b.eval(api('PUT', 'api/v1/me/home-folder', { path: 'Photos/2025 Mountains' }));
        // Recent files: opened oldest first, so the trip diary tops the list (forgotten after, as Home).
        for (const path of ['Documents/Huts.csv', 'Documents/Hut handbook.pdf', 'Documents/Trip diary.txt'])
            await b.eval(api('POST', 'api/v1/me/recent-files', { path }));
        // A saved search, for the Saved searches card (removed after, as Home).
        await b.eval(api('POST', 'api/v1/me/quick-links/search', { name: 'Beach photos', query: 't:Beach' }));
        // Favourites, for the Favourites card (taken out after, as Home).
        await b.eval(api('PUT', 'api/v1/me/favourites/batch', { paths: FAVOURITES, favourite: true }));
        // Continue: a video, a PDF and a book started (forgotten after, as Home), the book last.
        for (const [path, position, duration] of CONTINUED)
            await b.eval(api('PUT', 'api/v1/me/playback', { path, position, duration }));
        await b.open('', 3000);
        await b.shot(OUT + 'dashboard.png', { x: 0, y: 0, width: 1280, height: 800 });
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('dashboard', 3000);
        await phone.shot(OUT + 'phone-dashboard.png');
        await phone.close();
        // Arrange: the bar with a card to add, each card's arrows; cancelled, so nothing is saved.
        await b.click('.dashboard-arrange-open');
        await b.waitFor('.dashboard-arrange');
        // One card taken off, so Add a card offers it.
        await b.click('[data-widget="notifications"] [data-move="remove"]');
        await b.shot(OUT + 'dashboard-arrange.png', { x: 0, y: 0, width: 1280, height: 640 });
        await b.click('[data-arrange="cancel"]');
        await b.eval(api('DELETE', 'api/v1/me/home-folder'));
        await b.eval(api('DELETE', 'api/v1/me/recent-files'));
        await b.eval(api('PUT', 'api/v1/me/favourites/batch', { paths: FAVOURITES, favourite: false }));
        await b.eval(api('PUT', 'api/v1/me/playback/batch', { paths: CONTINUED.map(([path]) => path), watched: false }));
        await b.eval(`fetch('api/v1/me/quick-links', { headers: { 'X-SFE-Request': '1' } }).then(r => r.json())
            .then(links => Promise.all(links.filter(l => l.query).map(l => fetch('api/v1/me/quick-links?id=' + l.id,
                { method: 'DELETE', headers: { 'X-SFE-Request': '1' } })))).then(() => 1)`);
        await b.close();
    },
    /** The folder tree: the sidebar's Folders section, the folder listed revealed; on a phone, its sheet. */
    async folderTree() {
        const b = await session();
        await b.open('?path=Photos%2F2025%20Mountains', 2500);
        await b.shot(OUT + 'folder-tree.png', { x: 0, y: 60, width: 260, height: 560 });
        await b.close();
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('?path=Photos%2F2025%20Mountains', 2500);
        await phone.clickTitle('Show the folders of the library as a tree.');
        await sleep(1200);
        await phone.shot(OUT + 'phone-folder-tree.png');
        await phone.close();
    },
    /**
     * The installed app on a phone: Install SFE in the ⋮ menu (Chromium's offer, sent by hand: a headless browser
     * never makes one), and the page uploading files shared from another app (the worker's inbox filled by hand).
     */
    async phones() {
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('?path=Photos', 2500);
        await phone.eval(`window.dispatchEvent(Object.assign(new Event('beforeinstallprompt', { cancelable: true }),
            { prompt: () => Promise.resolve() })); 1`);
        await phone.clickTitle('Scanning, administration, your account and more.');
        await sleep(600);
        await phone.shot(OUT + 'phone-install.png');
        await phone.eval(`(async () => {
            const cache = await caches.open('sfe-share-inbox');
            const names = ['Sunrise.jpg', '2025 Mountains/Summit.jpg'];
            for (const [index, name] of names.entries()) {
                const photo = await (await fetch('api/v1/files/raw/Photos/' + encodeURI(name))).blob();
                const headers = { 'Content-Type': 'image/jpeg', 'X-Sfe-Name': encodeURIComponent('IMG_2025120' + (index + 1)
                    + '.jpg'), 'X-Sfe-Modified': String(Date.now()) };
                await cache.put(new URL('share-inbox/' + index, document.baseURI), new Response(photo, { headers }));
            }
            return 1;
        })()`);
        await phone.open('received', 2500);
        await phone.shot(OUT + 'phone-received.png');
        await phone.eval(`caches.delete('sfe-share-inbox').then(() => 1)`);
        await phone.close();
    },
    async quickLinks() {
        const b = await session();
        await b.open('?path=Photos');
        await b.shot(OUT + 'quick-links.png', { x: 0, y: 60, width: 260, height: 220 });
        // A folder card dragged between the first two links: the line shows where it goes.
        const second = await b.rect('li.quick-link:nth-child(2)');
        await b.drag('.folder-item[data-path="Photos/2024 Beach trip"] a.folder', second.x + 60, second.y + 4, { drop: false });
        await sleep(400);
        await b.shot(OUT + 'quick-links-drag.png');
        await b.send('Input.dispatchDragEvent', { type: 'dragCancel', x: 0, y: 0, data: { items: [], dragOperationsMask: 1 } }).catch(() => { });
        await b.close();
        // Phones: the drawer, in the edit mode (no drag and drop there).
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('?path=Photos');
        await phone.clickTitle('Show the sidebar');
        await phone.clickTitle('Edit the quick links: move');
        await sleep(400);
        await phone.shot(OUT + 'phone-quick-links.png');
        await phone.close();
    },
    /**
     * Home above the quick links (the administrator's own choice, forgotten after: the other scenes' sidebars have
     * none), and a group's Home folder field typed but not saved.
     */
    async homeFolder() {
        const b = await session();
        await b.open('?path=Photos');
        await b.eval(api('PUT', 'api/v1/me/home-folder', { path: 'Photos/2025 Mountains' }));
        await b.open('?path=Photos%2F2025%20Mountains');
        await b.shot(OUT + 'home-folder.png', { x: 0, y: 60, width: 260, height: 250 });
        await b.eval(api('DELETE', 'api/v1/me/home-folder'));
        await b.open(admin('access', 'groups'), 2000);
        await b.clickTitle('Change what Users may do');
        await sleep(800);
        await b.eval(`(() => {
            const input = document.querySelector('#group-home');
            input.value = 'Homes/{user}';
            input.dispatchEvent(new Event('input'));
            input.closest('.field').scrollIntoView({ block: 'center' });
            return 1;
        })()`);
        await sleep(400);
        const field = await b.rect('#group-home');
        await b.shot(OUT + 'group-home-folder.png', { x: field.x - 16, y: field.y - 48, width: field.width + 32, height: 124 });
        await b.close();
    },
    /**
     * Storage limits (agents/docs/features/quotas.md): the sidebar's bar inside the administrator's own home folder,
     * limited so that it is about 80 % full; the Accounts page with a default limit and sam's home folder (the Users
     * group's default made `Documents` for the shot); the limit field of sam's editor. Everything put back after: the
     * other scenes show no limit and no home folder.
     */
    async quotas() {
        const b = await session({ height: 900 });
        await b.goto(BASE, 1500);
        const me = await b.eval(`fetch('api/v1/session').then(r => r.json()).then(s => s.user.id)`);
        const users = await b.eval(`fetch('api/v1/access/groups').then(r => r.json()).then(g => JSON.stringify(g.find(x => x.builtIn === 'users')))`).then(JSON.parse);
        const usersWith = (homeFolder) => ({ name: users.name, externalName: users.externalName, rights: users.rights, memberIds: users.memberIds, homeFolder });
        await b.eval(api('PUT', 'api/v1/me/home-folder', { path: 'Photos/2025 Mountains' }));
        await b.eval(api('PUT', `api/v1/access/groups/${users.id}`, usersWith('Documents')));
        await b.eval(api('POST', 'api/v1/access/quotas/count'));
        // The worker counts within a few seconds of the change.
        let used = null;
        for (let i = 0; i < 40 && !used; i++) {
            await sleep(500);
            used = await b.eval(`fetch('api/v1/me/quota').then(r => r.json()).then(q => q.usedBytes)`);
        }
        const megabytes = Math.max(1, Math.ceil(used / 0.8 / 1048576));
        await b.eval(api('PUT', `api/v1/access/quotas/${me}`, { limitMegabytes: megabytes }));
        await b.eval(api('PUT', 'api/v1/access/quotas/default', { megabytes: 51200 }));
        await b.open('?path=Photos%2F2025%20Mountains', 2500);
        // The sidebar is taller than the window: its end (the bar and its numbers) scrolled into view first.
        await b.eval(`document.querySelector('.storage-bar').scrollIntoView({ block: 'end' }); 1`);
        await sleep(300);
        const bar = await b.rect('.storage-bar');
        await b.shot(OUT + 'storage-limit.png', { x: 0, y: bar.y - 40, width: 260, height: bar.height + 80 });
        await b.open(admin('access', 'accounts'), 2500);
        await b.shot(OUT + 'storage-limits.png');
        await b.clickTitle('Change sam');
        await sleep(1200);
        await b.eval(`document.querySelector('.account-quota').scrollIntoView({ block: 'center' }); 1`);
        await sleep(400);
        const field = await b.rect('.access-space');
        await b.shot(OUT + 'account-quota.png', { x: field.x - 8, y: field.y - 8, width: field.width + 16, height: field.height + 16 });
        // Put back: no limit, no default, no home folder.
        await b.eval(api('PUT', `api/v1/access/quotas/${me}`, { limitMegabytes: null }));
        await b.eval(api('PUT', 'api/v1/access/quotas/default', { megabytes: null }));
        await b.eval(api('DELETE', 'api/v1/me/home-folder'));
        await b.eval(api('PUT', `api/v1/access/groups/${users.id}`, usersWith('')));
        await b.close();
    },
    async menu() {
        const b = await session();
        await b.open('?path=Photos');
        await b.clickTitle('Scanning, administration');
        await b.shot(OUT + 'main-menu.png');
        await b.close();
    },
    /** Undo in the ⋮ menu after a new folder (Shift+N); the folder deleted for good after, for the other scenes. */
    async undo() {
        const b = await session();
        await b.open('?path=Documents');
        await b.key('N', 'KeyN', 78, 8);
        await sleep(500);
        await b.type('Receipts');
        await b.click('button[form="name-dialog-form"]');
        await sleep(1000);
        await b.clickTitle('Scanning, administration');
        await sleep(300);
        const menu = await b.rect('#menu');
        await b.shot(OUT + 'undo-menu.png', { x: menu.x - 8, y: 0, width: menu.width + 16, height: menu.y + 220 });
        await b.eval(api('POST', 'api/v1/files/delete', { paths: ['Documents/Receipts'], permanent: true }));
        await b.close();
    },
    /**
     * The notification centre, on a computer and on a phone: a few messages written where the browser keeps them
     * (`sfe.notifications.<space>.<account>`), as the toasts of a working session would have left them.
     */
    async notifications() {
        const minutes = m => Date.now() - m * 60_000;
        const kept = [
            { id: 'd1', message: 'Could not move “Scan 12.pdf”: a file of this name is in use.', level: 'error', at: minutes(1), read: false, links: [] },
            { id: 'd2', message: '3 items moved to “2024 Beach trip”.', level: 'success', at: minutes(4), read: true, links: [{ label: 'Open', title: 'Open “2024 Beach trip”.', link: '/?path=Photos%2F2024+Beach+trip' }] },
            { id: 'd3', message: '“Holiday.zip” extracted to “Holiday”.', level: 'success', at: minutes(26), read: true, links: [{ label: 'Open', title: 'Open “Holiday”.', link: '/?path=Documents%2FHoliday' }] },
            { id: 'd4', message: 'Settings of the whole server saved. Those of this space need fixing.', level: 'warning', at: minutes(95), read: false, links: [] },
            { id: 'd5', message: 'Index updated: 12 folders scanned · 348 files indexed', level: 'success', at: minutes(60 * 26), read: true, links: [] },
        ];
        const seed = `fetch('api/v1/config').then(r => r.json()).then(c => { localStorage.setItem('sfe.notifications.' + (c.tenant?.id ?? 0) + '.' + (c.user?.id ?? 0), ${JSON.stringify(JSON.stringify(kept))}); return 1; })`;
        const b = await session();
        await b.open('?path=Photos');
        await b.eval(seed);
        await b.open('?path=Photos');
        await b.clickTitle('Notifications');
        await sleep(300);
        const panel = await b.rect('#notifications');
        await b.shot(OUT + 'notifications.png', { x: panel.x - 8, y: 0, width: panel.width + 16, height: panel.y + panel.height + 8 });
        await b.close();
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('?path=Photos');
        await phone.eval(seed);
        await phone.open('?path=Photos');
        await phone.clickTitle('Notifications');
        await sleep(400);
        await phone.shot(OUT + 'phone-notifications.png');
        await phone.close();
    },
    /** The list of keys (?) over a folder, and the command palette (Ctrl+K) finding folders by a word. */
    async keyboard() {
        const b = await session();
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        await b.key('?', 'Slash', 191, 8);
        await sleep(800);
        await b.shot(OUT + 'keyboard-shortcuts.png');
        await b.key('Escape', 'Escape', 27);
        await sleep(300);
        await b.key('k', 'KeyK', 75, 2);
        await sleep(800);
        await b.type('photos');
        await sleep(1500);
        await b.shot(OUT + 'command-palette.png');
        await b.close();
    },
    /** The help: a page with the contents beside it, a search, and the contents on a phone. */
    async help() {
        const b = await session();
        await b.open('help?page=user-guide%2Fbrowsing.md', 3000);
        await b.shot(OUT + 'help-page.png');
        await b.eval(`(() => { const i = document.querySelector('.help-search'); i.value = 'trash'; i.dispatchEvent(new Event('input')); return 1; })()`);
        await sleep(500);
        await b.shot(OUT + 'help-search.png');
        await b.close();
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('help?page=user-guide%2Fbrowsing.md', 3000);
        await phone.clickTitle("Show the list of the help's pages");
        await sleep(400);
        await phone.shot(OUT + 'phone-help.png');
        await phone.close();
    },
    /**
     * The new-space wizard: its folder step with Photos picked, its review, and the folder step on a phone; the
     * share-a-folder wizard's level step; the add-a-connection wizard's who step (a Dropbox app key set meanwhile).
     */
    async wizards() {
        const pickPhotos = async (b) => {
            // The allowed root here is tests/samples: its sample library holds Photos.
            await sleep(1000);
            await b.clickTitle('Choose “');
            // The first place is the samples folder (then its library) or, now, the library itself.
            const inSamples = await b.eval(`[...document.querySelectorAll('.folder-picker button')]
                .some((e) => e.textContent.trim() === 'library')`);
            if (inSamples) await b.clickText('.folder-picker button', 'library');
            await b.clickText('.folder-picker button', 'Photos');
            await maskSamples(b);
            // The library of the work folder (<tmp>/sfe-docs/library), where the picker now starts.
            await mask(b);
        };
        /** This checkout's sample library (its path, as the picker and the review show it) as D:\Media. */
        const maskSamples = (b) => b.eval(`(() => {
            const re = /[A-Z]:[\\\\/][^\\s"']*?[\\\\/]tests[\\\\/]samples(?:[\\\\/]library)?/gi;
            const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
            for (let n; (n = walker.nextNode());) n.nodeValue = n.nodeValue.replace(re, 'D:\\\\Media');
            return 1;
        })()`);
        const b = await session({ height: 760 });
        await b.open('wizard?id=new-space', 2500);
        await pickPhotos(b);
        await b.shot(OUT + 'wizard-new-space.png');
        await b.click('.wizard-actions [type="submit"]');
        await sleep(1000);
        await b.click('.wizard-actions [type="submit"]');
        await sleep(1000);
        await b.click('.wizard-fields input[type="checkbox"]');
        await b.click('.wizard-actions [type="submit"]');
        await sleep(1000);
        await maskSamples(b);
        await mask(b);
        await b.shot(OUT + 'wizard-review.png');
        // The share-a-folder wizard on its level step (not finished: the rule would change the other scenes).
        await b.open('wizard?id=share-folder', 2500);
        await b.clickText('.folder-picker button', 'Photos');
        await b.clickText('.folder-picker button', 'Family');
        await b.click('.wizard-actions [type="submit"]');
        await sleep(1000);
        await b.clickText('.wizard-fields label.check', 'Users');
        await b.click('.wizard-actions [type="submit"]');
        await sleep(1000);
        await b.clickText('.wizard-fields label.check', 'Read only');
        await b.shot(OUT + 'wizard-share-folder.png');
        // The add-a-connection wizard on its who step (not finished: no Dropbox account here). Dropbox is offered
        // once it has an app key: set for the shot, cleared after.
        const appKey = (key) => `fetch('api/v1/settings?level=server', { method: 'PATCH', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: JSON.stringify({ values: { 'connections.dropbox.appKey': ${JSON.stringify(key)} } }) }).then(r => r.status)`;
        await b.eval(appKey('docsappkey123'));
        await b.open('wizard?id=add-connection', 2500);
        await b.clickText('.wizard-fields label.check', 'Dropbox');
        await b.click('.wizard-actions [type="submit"]');
        await sleep(1000);
        await b.clickText('.wizard-fields label.check', 'This space');
        await sleep(500);
        await b.eval(`(() => {
            const select = [...document.querySelectorAll('.add-connection-group')]
                .find((label) => label.textContent.includes('Users'))?.querySelector('select');
            if (!select) return 0;
            select.value = 'read';
            select.dispatchEvent(new Event('change'));
            return 1;
        })()`);
        await sleep(300);
        await b.shot(OUT + 'wizard-add-connection.png');
        await b.eval(appKey(null));
        await b.close();
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('wizard?id=new-space', 2500);
        await pickPhotos(phone);
        await phone.shot(OUT + 'phone-wizard.png');
        await phone.close();
    },
    /**
     * The keep alive indicator of the ⋮ menu: keep alive turned on with a more folder that doesn't exist, so that its
     * ping fails (the yellow !); then turned off again for the other scenes.
     */
    async keepAliveMenu() {
        const b = await session();
        const settings = values => `fetch('api/v1/settings?level=tenant', { method: 'PATCH', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: JSON.stringify({ values: ${JSON.stringify(values)} }) }).then(r => r.status)`;
        await b.open('?path=Photos');
        await b.eval(settings({ 'keepAlive.mode': 'always', 'keepAlive.folders': ['Gone'] }));
        await sleep(2000);
        await b.open('?path=Photos', 3000);
        await b.clickTitle('Scanning, administration');
        await b.shot(OUT + 'main-menu-keep-alive.png', { x: 960, y: 0, width: 320, height: 200 });
        await b.eval(settings({ 'keepAlive.mode': 'off', 'keepAlive.folders': [] }));
        await b.close();
    },
    /** The slideshow over the viewer (P), paused so that its bar stays for the shot. */
    async slideshow() {
        const b = await session();
        await b.open('?path=Photos%2F2025%20Mountains');
        await b.click('a.item-link[href*="Summit"]');
        await sleep(2500);
        await b.key('p', 'KeyP', 80);
        await sleep(1500);
        await b.key(' ', 'Space', 32);
        await sleep(800);
        await b.shot(OUT + 'viewer-slideshow.png');
        await b.close();
    },
    async viewer() {
        const b = await session();
        await b.open('?path=Photos%2F2025%20Mountains');
        await b.click('a.item-link[href*="Summit"]');
        await sleep(2500);
        await b.shot(OUT + 'viewer.png');
        // Actual size: a click on the summit, then a drag with the hand.
        const picture = await b.rect('.viewer-stage > img');
        const x = picture.x + picture.width * 0.6, y = picture.y + picture.height * 0.35;
        await b.mouse('mouseMoved', x, y);
        await b.mouse('mousePressed', x, y);
        await b.mouse('mouseReleased', x, y);
        await sleep(500);
        await b.mouse('mousePressed', x, y);
        await b.mouse('mouseMoved', x - 120, y - 60, { buttons: 1 });
        await sleep(300);
        await b.shot(OUT + 'viewer-actual-size.png');
        await b.mouse('mouseReleased', x - 120, y - 60);
        await b.key('z', 'KeyZ', 90);
        await sleep(500);
        // The viewer's menu, from a right click on the picture.
        const shown = await b.rect('.viewer-stage > img');
        const mx = shown.x + shown.width * 0.3, my = shown.y + shown.height * 0.3;
        await b.mouse('mouseMoved', mx, my);
        await b.mouse('mousePressed', mx, my, { button: 'right' });
        await b.mouse('mouseReleased', mx, my, { button: 'right' });
        await sleep(500);
        await b.shot(OUT + 'viewer-menu.png');
        await b.key('Escape', 'Escape', 27);
        await sleep(300);
        await b.click('.viewer button[aria-label="More actions"]');
        await sleep(300);
        await b.click('.item-menu [data-entry="editPicture"]');
        await sleep(2000);
        await b.shot(OUT + 'image-editor.png');
        // The ratios are listed by the ratio picker of the options bar.
        await b.click('.aspect-pick');
        await sleep(400);
        await b.shot(OUT + 'image-editor-ratios.png');
        await b.clickText('button', '16:9');
        await sleep(800);
        await b.shot(OUT + 'image-editor-crop.png');
        // Rotate and flip: a quarter turn to the right, made at once.
        await b.click('[data-tool="rotate"]');
        await sleep(300);
        await b.click('[data-turn="rotate-right"]');
        await sleep(800);
        await b.shot(OUT + 'image-editor-rotate.png');
        // Drawing: an arrow pointing at the sun and a box around it, after the turn is undone.
        await b.click('button[aria-label="Undo"]');
        await sleep(600);
        const drag = async (tool, from, to) => {
            await b.click(`[data-tool="${tool}"]`);
            await sleep(300);
            const box = await b.rect('.draw-layer');
            const at = ([x, y]) => [box.x + box.width * x, box.y + box.height * y];
            await b.mouse('mouseMoved', ...at(from));
            await b.mouse('mousePressed', ...at(from));
            for (let i = 1; i <= 6; i++) {
                const step = [from[0] + ((to[0] - from[0]) * i) / 6, from[1] + ((to[1] - from[1]) * i) / 6];
                await b.mouse('mouseMoved', ...at(step), { buttons: 1 });
            }
            await b.mouse('mouseReleased', ...at(to));
            await sleep(400);
        };
        await drag('rect', [0.4, 0.22], [0.62, 0.5]);
        await drag('arrow', [0.15, 0.8], [0.38, 0.5]);
        await b.shot(OUT + 'image-editor-draw.png');
        // Text: a caption where the arrow starts, placed by a click on its tool's button (the box loses the focus).
        await b.click('[data-tool="text"]');
        await sleep(300);
        const textBox = await b.rect('.text-layer');
        await b.mouse('mouseMoved', textBox.x + textBox.width * 0.06, textBox.y + textBox.height * 0.84);
        await b.mouse('mousePressed', textBox.x + textBox.width * 0.06, textBox.y + textBox.height * 0.84);
        await b.mouse('mouseReleased', textBox.x + textBox.width * 0.06, textBox.y + textBox.height * 0.84);
        await sleep(300);
        await b.type('The summit at dawn');
        await sleep(300);
        await b.shot(OUT + 'image-editor-text.png');
        await b.click('[data-tool="text"]');
        await sleep(600);
        // Select: the arrow picked, its box and its two handles shown.
        await b.click('[data-tool="select"]');
        await sleep(300);
        const selectBox = await b.rect('.select-layer');
        const onArrow = [selectBox.x + selectBox.width * 0.265, selectBox.y + selectBox.height * 0.65];
        await b.mouse('mouseMoved', ...onArrow);
        await b.mouse('mousePressed', ...onArrow);
        await b.mouse('mouseReleased', ...onArrow);
        await sleep(500);
        await b.shot(OUT + 'image-editor-select.png');
        await b.close();
        // A phone: the picture, then the tool's options and the tools within reach of a thumb.
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('?path=Photos%2F2025%20Mountains');
        await phone.click('a.item-link[href*="Summit"]');
        await sleep(2000);
        await phone.click('.viewer button[aria-label="More actions"]');
        await sleep(400);
        await phone.click('.item-menu [data-entry="editPicture"]');
        await sleep(2000);
        await phone.shot(OUT + 'image-editor-phone.png');
        await phone.close();
    },
    /** Text files in the viewer: a script highlighted, then a log with the find bar. */
    async textViewer() {
        const b = await session();
        await b.open('?path=Documents');
        await b.click('a.item-link[title^="Rename photos.ps1"]');
        await sleep(2500);
        await b.shot(OUT + 'text-viewer.png');
        await b.close();
        const log = await session();
        await log.open('?path=Documents');
        await log.click('a.item-link[title^="Photo backup.log"]');
        await sleep(2500);
        await log.click('.viewer .text-toolbar button[aria-label="Find"]');
        await sleep(300);
        await log.type('IMG_2231');     // the find bar's field has the focus
        await log.key('Enter', 'Enter', 13);
        await sleep(600);
        await log.shot(OUT + 'text-viewer-find.png');
        await log.close();
        // A phone: a JSON file's bar on one line, the buttons that don't fit in its "⋯" menu (a log's fits at 390 px).
        const logPhone = await session({ width: 390, height: 844, mobile: true });
        await logPhone.open('?path=Documents');
        await logPhone.click('a.item-link[title^="Trip plan.json"]');
        await sleep(2500);
        await logPhone.click('.viewer .text-toolbar > .overflow-more.shown');
        await sleep(600);
        await logPhone.shot(OUT + 'text-viewer-phone-more.png');
        await logPhone.close();
        // Prose: the reading settings, in sepia.
        const diary = await session();
        await diary.open('?path=Documents');
        await diary.click('a.item-link[title^="Trip diary.txt"]');
        await sleep(2500);
        await diary.click('.viewer .text-toolbar button[aria-label="Reading settings"]');
        await sleep(300);
        await diary.click('.reading-theme[data-reader-theme="sepia"]');
        await sleep(1200);
        await diary.shot(OUT + 'text-reading-settings.png');
        await diary.close();
        // Editing (nothing saved: the sample stays as it is for the other shots).
        const notes = await session();
        await notes.open('?path=Documents');
        await notes.click('a.item-link[title^="Trip diary.txt"]');
        await sleep(2500);
        await notes.click('.viewer [data-edit]');
        await sleep(400);
        await notes.key('End', 'End', 35, 2);     // Ctrl+End: after the last line
        await notes.type('\n\nDay 6 — back home. Unpack, wash the boots, print the best photos.');
        await sleep(600);
        await notes.shot(OUT + 'text-editor.png');
        await notes.click('.viewer [data-save-copy]');
        await sleep(600);
        await notes.shot(OUT + 'text-editor-copy.png');
        await notes.close();
        // Markdown: rendered with its outline, then side by side with its source.
        const guide = await session();
        await guide.open('?path=Documents');
        await guide.click('a.item-link[title^="Hiking guide.md"]');
        await sleep(3000);
        await guide.shot(OUT + 'markdown-viewer.png');
        await guide.clickText('.markdown-mode', 'Split');
        await sleep(1500);
        await guide.shot(OUT + 'markdown-split.png');
        await guide.close();
        // JSON: the tree with a member selected, then side by side with its source, filtered.
        const plan = await session();
        await plan.open('?path=Documents');
        await plan.click('a.item-link[title^="Trip plan.json"]');
        await sleep(2500);
        await plan.click('.json-row[data-path="/days/1/route"]');
        await sleep(400);
        await plan.shot(OUT + 'json-viewer.png');
        await plan.clickText('.markdown-mode', 'Split');
        await plan.eval(`(() => { const box = document.querySelector('.json-filter'); box.value = 'chamonix'; box.dispatchEvent(new Event('input')); return 1; })()`);
        await sleep(1500);
        await plan.shot(OUT + 'json-split.png');
        await plan.close();
        // CSV: a table sorted by a column, a cell selected.
        const huts = await session();
        await huts.open('?path=Documents');
        await huts.click('a.item-link[title^="Huts.csv"]');
        await sleep(2500);
        await huts.click('.csv-sort[data-column="2"]');
        await sleep(300);
        await huts.click('.csv-sort[data-column="2"]');
        await sleep(300);
        await huts.click('.csv-body [data-record="4"] [data-column="0"]');
        await sleep(400);
        await huts.shot(OUT + 'csv-viewer.png');
        await huts.close();
        // Subtitles: the cues, one selected (Play: the video next to them).
        const subtitles = await session();
        await subtitles.open('?path=Videos%2FHolidays');
        await subtitles.click('a.item-link[title^="Campfire.en.srt"]');
        await sleep(2500);
        await subtitles.click('.subtitle-cue[data-cue="2"]');
        await sleep(400);
        await subtitles.shot(OUT + 'subtitles-viewer.png');
        await subtitles.close();
        // PDF: drawn by pdf.js (worker, standard fonts and styles served by the app), its outline beside it.
        const handbook = await session();
        await handbook.open('?path=Documents');
        await handbook.click('a.item-link[title^="Hut handbook.pdf"]');
        await sleep(4000);
        const drawn = await handbook.eval(`document.querySelectorAll('.pdfViewer .page canvas').length`);
        console.log(`pdf pages drawn: ${drawn}`);
        if (!drawn)
            throw new Error('pdf.js drew no page');
        await handbook.shot(OUT + 'pdf-viewer.png');
        await handbook.close();
        // EPUB: two pages side by side with the contents, then the same book scrolled.
        const book = await session();
        await book.open('?path=Documents');
        await book.click('a.item-link[title^="Hut stories.epub"]');
        await sleep(3500);
        await book.click('.viewer [data-toc]');
        await book.click('.viewer .markdown-mode[data-mode="spread"]');
        await sleep(2500);
        const frames = await book.eval(`document.querySelectorAll('.epub-stage iframe').length`);
        console.log(`epub frames: ${frames}`);
        if (!frames)
            throw new Error('epub.js showed no page');
        await book.shot(OUT + 'epub-reader.png');
        await book.click('.viewer .markdown-mode[data-mode="scroll"]');
        await sleep(2500);
        await book.shot(OUT + 'epub-scroll.png');
        // Back as the docs' other shots expect (one page, no contents).
        await book.click('.viewer .markdown-mode[data-mode="pages"]');
        await book.click('.viewer [data-toc]');
        await book.close();
        // A page of its own (a text file opened in a new tab).
        const page = await session();
        await page.open('view?path=Documents%2FRename%20photos.ps1');
        await sleep(1500);
        await page.shot(OUT + 'text-view-page.png');
        await page.close();
        // Phones: the settings as a sheet at the bottom.
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('?path=Documents');
        await phone.click('a.item-link[title^="Trip diary.txt"]');
        await sleep(2500);
        await phone.click('.viewer .text-toolbar button[aria-label="Reading settings"]');
        await sleep(800);
        await phone.shot(OUT + 'text-reading-phone.png');
        await phone.close();
    },
    async flash() {
        // Played by Ruffle (bundled) in its frame of no origin; the moon comes from a second movie of the folder.
        const b = await session();
        await b.open('?path=Documents%2FFlash');
        await b.click('a.item-link[title^="Hut at dusk.swf"]');
        await sleep(8000);
        const status = await b.eval(`document.querySelector('.flash-view .text-status')?.textContent ?? ''`);
        console.log(`flash movie played: ${status.trim()}`);
        if (!status.includes('SWF'))
            throw new Error('Ruffle played no movie');
        await b.shot(OUT + 'flash-viewer.png');
        await b.close();
    },
    async archive() {
        // A zip explored without unpacking it: its folders, then a folder of photos inside it.
        const b = await session();
        await b.open('?path=Documents');
        await b.click('a.item-link[title^="Mountain trip.zip"]');
        await sleep(2500);
        const rows = await b.eval(`document.querySelectorAll('.archive-body .archive-row:not(.placeholder)').length`);
        console.log(`archive rows: ${rows}`);
        if (rows < 3)
            throw new Error('the archive viewer listed nothing');
        await b.shot(OUT + 'archive-viewer.png');
        await b.eval(`[...document.querySelectorAll('.archive-open')].find(e => e.textContent.trim() === 'Day 2 - Summit').click(); 1`);
        await sleep(1500);
        await b.shot(OUT + 'archive-viewer-folder.png');
        // A photo of the archive shown in place of the list.
        await b.eval(`[...document.querySelectorAll('.archive-open')].find(e => e.textContent.trim() === 'Summit.jpg').click(); 1`);
        await sleep(1500);
        if (!await b.eval(`document.querySelector('[data-entry-picture]')?.naturalWidth > 0`))
            throw new Error('the photo of the archive was not shown');
        await b.shot(OUT + 'archive-entry.png');
        await b.eval(`document.querySelector('[data-back]').click(); 1`);
        await sleep(500);

        const menuOf = async path => {
            await b.eval(`document.querySelector('[data-path="${path}"]').dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: 420, clientY: 320 })); 1`);
            await sleep(600);
        };
        const typeInto = (selector, value) => b.eval(`{ const box = document.querySelector('${selector}'); box.value = ${JSON.stringify(value)}; box.dispatchEvent(new Event('input')); } 1`);

        // Extract…: the archive's menu in the listing, then its dialog (into a new folder, beside it).
        await b.open('?path=Documents');
        await menuOf('Documents/Mountain trip.zip');
        // An archive's extractions are under "Archive ▸".
        await b.eval(`document.querySelector('[data-entry="archive"]').click(); 1`);
        await sleep(400);
        await b.eval(`document.querySelector('[data-entry="extract"]').click(); 1`);
        await sleep(1200);
        await b.shot(OUT + 'extract-dialog.png');
        await b.key('Escape', 'Escape', 27);
        await sleep(400);

        // Compress…: a folder's menu, the password typed twice and what it protects.
        await b.open('?path=Photos');
        await menuOf('Photos/2025 Mountains');
        await b.eval(`document.querySelector('[data-entry="compress"]').click(); 1`);
        await sleep(800);
        await typeInto('[data-zip-password]', 'blue-hour-at-the-hut');
        await sleep(300);
        await typeInto('[data-zip-confirm]', 'blue-hour-at-the-hut');
        await sleep(600);
        await b.shot(OUT + 'compress-dialog.png');
        await b.key('Escape', 'Escape', 27);
        await sleep(400);

        // A zip with a password, made by SFE: a protected file clicked asks for it. Deleted after, for the other scenes.
        const zip = 'Documents/Private.zip';
        await b.eval(api('POST', 'api/v1/files/jobs/compress', {
            paths: ['Documents/Trip diary.txt', 'Photos/2025 Mountains/Summit.jpg', 'Photos/2025 Mountains/Blue hour.jpg', 'Photos/2025 Mountains/Blue hour.jpg'],
            target: 'Documents', name: 'Private', level: 6, skipCompressed: true, password: 'blue-hour-at-the-hut',
        }));
        await sleep(4000);
        await b.open('view?path=' + enc(zip));
        await b.eval(`[...document.querySelectorAll('button.archive-open')].find(e => e.textContent.trim() === 'Trip diary.txt').click(); 1`);
        await sleep(800);
        if (!await b.eval(`Boolean(document.querySelector('[data-password-box]'))`))
            throw new Error('a protected file asked for no password');
        await b.shot(OUT + 'archive-password.png');
        await b.eval(api('POST', 'api/v1/files/delete', { paths: [zip], permanent: true }));
        await b.close();
    },
    async video() {
        const b = await session();
        await b.open('?path=Videos%2FHolidays');
        await b.click('a.item-link[href*="Mountain"]');
        await sleep(2500);
        await b.eval(`(async () => { const v = document.querySelector('video'); v.pause(); v.currentTime = 12.4; await new Promise(r => setTimeout(r, 800)); return v.currentTime; })()`);
        await b.mouse('mouseMoved', 640, 400);
        await sleep(400);
        await b.shot(OUT + 'video-viewer.png');
        // Trickplay above the seek bar (with ffmpeg: frames made by seed.mjs).
        const seek = await b.rect('input.player-seek');
        await b.mouse('mouseMoved', seek.x + seek.width * 0.62, seek.y + seek.height / 2);
        await sleep(1500);
        await b.shot(OUT + 'player-trickplay.png');
        await b.goto(BASE + 'player?path=' + enc('Videos/Timelapses/Sunset timelapse.webm') + '&t=14', 3000);
        await b.eval(`(async () => { const v = document.querySelector('video'); v.pause(); await new Promise(r => setTimeout(r, 500)); return 1; })()`);
        await b.mouse('mouseMoved', 640, 400);
        await sleep(400);
        await b.shot(OUT + 'player-page.png');
        // Resume: a video stopped part-way goes on from there, with its Start over button for a few seconds.
        await b.eval(api('PUT', 'api/v1/me/playback', { path: 'Videos/Holidays/Beach walk.webm', position: 15, duration: 40 }));
        await b.open('?path=Videos%2FHolidays', 2500);
        await b.click('a.item-link[href*="Beach"]');
        await b.waitFor('.resume-offer');
        await b.eval(`(async () => { document.querySelector('video').pause(); await new Promise(r => setTimeout(r, 600)); return 1; })()`);
        await b.mouse('mouseMoved', 640, 400);
        await sleep(300);
        await b.shot(OUT + 'player-resume.png');
        await forgetPlayback(b);
        await b.close();
        // A phone: the controls on one line, those that don't fit in the "⋯" menu.
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('?path=Videos%2FHolidays');
        await phone.click('a.item-link[href*="Mountain"]');
        await sleep(2500);
        await phone.eval(`(async () => { const v = document.querySelector('video'); v.pause(); v.currentTime = 12.4; await new Promise(r => setTimeout(r, 800)); return 1; })()`);
        await phone.click('.player-row .overflow-more.shown');
        await sleep(600);
        await phone.shot(OUT + 'player-phone-more.png');
        await phone.key('Escape', 'Escape', 27);
        await forgetPlayback(phone);
        await phone.close();
    },
    // Markers on the seek bar, the Markers panel and an A-B loop (video-player.md#markers-and-a-b-loop).
    async markers() {
        const b = await session();
        const film = 'Videos/Holidays/Beach walk.webm';
        await b.eval(api('POST', 'api/v1/videos/markers', { path: film, seconds: 6, label: 'Waves on the rocks', shared: true }));
        await b.eval(api('POST', 'api/v1/videos/markers', { path: film, seconds: 27, label: 'The seagull', shared: false }));
        await b.open('?path=Videos%2FHolidays', 2500);
        await b.click('a.item-link[href*="Beach"]');
        await sleep(2500);
        const at = (seconds) => `(async () => { const v = document.querySelector('video'); v.pause(); v.currentTime = ${seconds}; await new Promise(r => setTimeout(r, 400)); return 1; })()`;
        const loop = (end) => `[...document.querySelectorAll('.marker-loop button')].find((e) => e.textContent.trim() === '${end}').click()`;
        await b.click('.player-markers-button');
        await sleep(500);
        await b.eval(at(14));
        await b.eval(loop('A'));
        await b.eval(at(22));
        await b.eval(loop('B'));
        await b.eval(at(17.5));
        await b.mouse('mouseMoved', 640, 400);
        await sleep(500);
        await b.shot(OUT + 'player-markers.png');
        await b.eval(`fetch('api/v1/videos/markers?path=${enc(film)}').then(r => r.json()).then((list) => Promise.all(list.map((m) => fetch('api/v1/videos/markers/' + m.id, { method: 'DELETE', headers: { 'X-SFE-Request': '1' } }))))`);
        await forgetPlayback(b);
        await b.close();
    },
    async videos() {
        const b = await session();
        await b.open('?path=Videos%2FHolidays', 5000);
        await b.shot(OUT + 'library-videos.png');
        // Hover preview: trickplay frames played over the thumbnail.
        await b.hover('.files > *:nth-child(2) img, .files > *:nth-child(2)');
        await sleep(2600);
        const tile = await b.rect('.files > *:nth-child(2)');
        await b.shot(OUT + 'trickplay-hover.png', { x: Math.max(0, tile.x - 16), y: Math.max(0, tile.y - 16), width: tile.width + 32, height: tile.height + 32 });
        await b.open('?path=Music', 3000);
        await b.clickTitle('Show the items as a list');
        await sleep(1200);
        await b.shot(OUT + 'library-audio.png', { x: 0, y: 0, width: 1280, height: 360 });
        await b.clickTitle('Show the items as a grid');
        // The audio player in the viewer, paused part-way through.
        await b.click('a.item-link[href*="Evening"]');
        await sleep(2500);
        await b.eval(`(async () => { const a = document.querySelector('sfe-audio-player audio'); a.pause(); a.currentTime = 37.2; await new Promise(r => setTimeout(r, 800)); return 1; })()`);
        await b.shot(OUT + 'audio-player.png');
        await b.close();
        // A phone: the controls that don't fit (the volume first) leave the row.
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('?path=Music');
        await phone.click('a.item-link[href*="Evening"]');
        await sleep(2500);
        await phone.eval(`(async () => { const a = document.querySelector('sfe-audio-player audio'); a.pause(); a.currentTime = 37.2; await new Promise(r => setTimeout(r, 800)); return 1; })()`);
        await phone.shot(OUT + 'audio-player-phone.png');
        await phone.close();
    },
    /**
     * The music player at the bottom of the page, its queue and a playlist in the viewer (mini-player.md,
     * playlists.md): a playlist written into Music for the shots only (one of its entries missing), played, paused
     * part-way through, then the page changed to Photos by its link (the player stays).
     */
    async music() {
        const list = path.join(process.env.SFE_LIBRARY, 'Music', 'Evening.m3u8');
        const entries = ['Evening walk.mp3', 'Lullaby.wav', 'Old favourites/Rain song.mp3', 'Morning tune.wav'];
        fs.writeFileSync(list, ['#EXTM3U', ...entries].join('\n') + '\n');
        const pause = `(async () => { const a = document.querySelector('sfe-mini-player audio'); a.pause(); a.currentTime = 37.2; await new Promise(r => setTimeout(r, 800)); return 1; })()`;
        const toPhotos = async b => {
            await b.eval(`document.querySelector('.crumbs a')?.click(); 1`);
            await sleep(1500);
            await b.eval(`document.querySelector('a.folder[href*="Photos"]')?.click(); 1`);
            await sleep(2500);
        };
        try {
            const b = await session();
            await b.open('?path=Music', 3000);
            await b.click('a.item-link[href*="Evening.m3u8"]');
            await sleep(2500);
            await b.shot(OUT + 'playlist-viewer.png');
            await b.click('[data-playlist-play]');
            await sleep(2500);
            await b.eval(pause);
            await toPhotos(b);
            await b.shot(OUT + 'music-player.png');
            await b.clickTitle('Show the tracks in the queue');
            await sleep(600);
            await b.shot(OUT + 'music-queue.png');
            await b.close();
            const phone = await session({ width: 390, height: 844, mobile: true });
            await phone.open('?path=Music', 3000);
            await phone.click('a.item-link[href*="Evening.m3u8"]');
            await sleep(2500);
            await phone.click('[data-playlist-play]');
            await sleep(2500);
            await phone.eval(pause);
            await toPhotos(phone);
            await phone.shot(OUT + 'music-player-phone.png');
            await phone.clickTitle('Show the tracks in the queue');
            await sleep(600);
            await phone.shot(OUT + 'music-queue-phone.png');
            await phone.close();
        } finally {
            fs.rmSync(list, { force: true });
        }
    },
    async tags() {
        const b = await session();
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        await b.click('button.tag-button');
        await sleep(1500);
        await b.shot(OUT + 'file-tags-dialog.png');
        await b.key('Escape', 'Escape', 27);
        await sleep(600);
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        for (const name of ['Dunes', 'Harbour', 'Night swim'])
            await b.realClick(`input[aria-label="Select “${name}.jpg”"]`);
        await sleep(600);
        await b.shot(OUT + 'selection-bar.png');
        await b.selectionMore('tags');
        await sleep(700);
        await b.shot(OUT + 'files-tags-dialog.png');
        await b.key('Escape', 'Escape', 27);
        await sleep(600);
        // A tag chip's menu (right click), in the list view where files show their tags.
        await b.eval(`localStorage.setItem('sfe.view', 'list'); 1`);
        await b.open('?path=Photos%2F2025%20Mountains');
        const chip = await b.rect('.row sfe-tag-chip');
        const cx = chip.x + Math.min(chip.width / 2, 20), cy = chip.y + chip.height / 2;
        await b.mouse('mouseMoved', cx, cy);
        await b.mouse('mousePressed', cx, cy, { button: 'right' });
        await b.mouse('mouseReleased', cx, cy, { button: 'right' });
        await sleep(500);
        const menu = await b.rect('.item-menu');
        const left = Math.max(0, Math.min(chip.x, menu.x) - 40), top = Math.max(0, Math.min(chip.y, menu.y) - 30);
        await b.shot(OUT + 'tag-menu.png', { x: left, y: top, width: Math.max(chip.x + chip.width, menu.x + menu.width) + 40 - left, height: Math.max(chip.y + chip.height, menu.y + menu.height) + 30 - top });
        await b.key('Escape', 'Escape', 27);
        await b.eval(`localStorage.removeItem('sfe.view'); 1`);
        await b.close();
        // A phone: the bar on one line, the count short, the buttons that don't fit in its "⋯" menu.
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('?path=Photos');
        await phone.eval(`document.querySelector('.select-box input').click(); 1`);
        await sleep(400);
        await phone.selectionMore('selectAll');
        await phone.click('.selection-more');
        await sleep(600);
        await phone.shot(OUT + 'selection-bar-phone.png');
        await phone.close();
    },
    async scopeTags() {
        const b = await session();
        await b.open('?path=Photos');
        await b.folderMenu('tags');
        await sleep(1200);
        await b.shot(OUT + 'scope-tags-dialog.png');
        await b.close();
    },
    async defaultTags() {
        const b = await session();
        await b.open('?path=Photos%2FFamily');
        await b.folderMenu('tags');
        await sleep(1200);
        await b.realClick('.default-picker input');
        await b.type('Sunset');
        await sleep(1200);
        await b.click('.default-picker .tag-options li');
        await sleep(800);
        await b.shot(OUT + 'default-tags-dialog.png');
        await b.close();
        // The folder's icon, its panel opened by a click.
        const h = await session();
        await h.open('?path=Photos');
        await h.realClick('.folder-item[data-path="Photos/Family"] .default-tags-button');
        await sleep(800);
        const card = await h.rect('.folder-item[data-path="Photos/Family"]');
        const panel = await h.rect('.default-tags-popover');
        const x = Math.max(0, Math.min(card.x, panel.x) - 16), y = Math.max(0, card.y - 16);
        await h.shot(OUT + 'default-tags-popover.png', { x, y, width: Math.max(card.x + card.width, panel.x + panel.width) + 16 - x,
            height: Math.max(card.y + card.height, panel.y + panel.height) + 16 - y });
        await h.close();
        // On a phone, a tap shows it along the bottom of the screen.
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('?path=Photos');
        await phone.realClick('.folder-item[data-path="Photos/Family"] .default-tags-button');
        await sleep(800);
        await phone.shot(OUT + 'phone-default-tags.png');
        await phone.close();
    },
    async search() {
        const b = await session();
        await b.open('?path=');
        await b.realClick('input[aria-label="Search"], .search-box input');
        await b.type('t:places -e:png s:>50kb');
        await b.key('Enter', 'Enter', 13);
        await sleep(3000);
        await b.shot(OUT + 'search-results.png');
        await b.searchOption('explainSearch');
        await b.shot(OUT + 'search-explain.png');
        await b.close();
    },
    /**
     * A search saved in the quick links: the dialog naming it (the query's wording proposed), then the sidebar with
     * it; removed after, so the other scenes' sidebars don't have it.
     */
    async favourites() {
        const b = await session();
        const shown = 'Photos/2025 Mountains/Blue hour.jpg';
        await b.open('?path=Photos');
        await b.eval(api('PUT', 'api/v1/me/favourites/batch', { paths: FAVOURITES, favourite: true }));
        await b.eval(api('PUT', 'api/v1/file-ratings', { path: shown, rating: 4 }));
        await b.open('?path=Photos%2F2025%20Mountains', 3000);
        // The mouse over a tile shows its empty heart; the favourites' hearts are filled.
        await b.hover('.files > *:nth-child(3)');
        await sleep(600);
        const grid = await b.rect('.files');
        await b.shot(OUT + 'favourites-tiles.png', { x: grid.x, y: grid.y, width: grid.width, height: 300 });
        await b.click('a.item-link[href*="Blue%20hour"]');
        await sleep(2500);
        await b.shot(OUT + 'viewer-rating.png', { x: 0, y: 0, width: 1280, height: 72 });
        await b.key('Escape', 'Escape', 27);
        // Opening it made it a recent file: forgotten, as the favourites and the rating, so the other scenes don't
        // show them.
        await b.eval(api('PUT', 'api/v1/me/favourites/batch', { paths: FAVOURITES, favourite: false }));
        await b.eval(api('PUT', 'api/v1/file-ratings', { path: shown, rating: 0 }));
        await b.eval(api('DELETE', 'api/v1/me/recent-files'));
        await b.close();
    },
    /**
     * A collection of photos from two folders, shared with the space and given a cover: its page, then the Add to
     * collection dialog of a file. Deleted after, so the other scenes' sidebars don't list it.
     */
    async collections() {
        const b = await session();
        await b.open('?path=Photos');
        const paths = [
            'Photos/2024 Beach trip/Sunset over the bay.jpg',
            'Photos/2025 Mountains/Blue hour.jpg',
            'Photos/2024 Beach trip/Lighthouse.jpg',
            'Photos/2025 Mountains/Summit.jpg',
            'Photos/Sunrise.jpg',
        ];
        const make = { name: 'Best of the year', shared: true, paths };
        const id = await b.eval(
            `fetch('api/v1/collections', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: ${JSON.stringify(JSON.stringify(make))} }).then(r => r.json()).then(c => c.id)`,
        );
        await b.eval(api('PUT', `api/v1/collections/${id}/cover`, { path: paths[1] }));
        await b.open(`?col=${id}`, 3500);
        await b.shot(OUT + 'collection-page.png');
        await b.open('?path=Photos%2F2025%20Mountains', 3000);
        await b.click('.files > *:nth-child(2) .item-menu-button');
        await sleep(500);
        // Under Organise (the item menu's groups).
        await b.click('[data-entry="organise"]');
        await sleep(300);
        await b.click('[data-entry="collection"]');
        await sleep(1000);
        await b.shot(OUT + 'collection-add.png');
        await b.key('Escape', 'Escape', 27);
        await b.eval(api('DELETE', `api/v1/collections/${id}`));
        await b.close();
    },
    /**
     * The Library health page, once every search has its count (they are read one after the other). Three empty junk
     * files are made in Documents first (indexed as its listing opens), and deleted for good after.
     */
    async health() {
        const b = await session({ height: 900 });
        const junk = ['Holiday video.mp4.part', '~$Budget.xlsx', 'notes.tmp'];
        await b.open('?path=');
        for (const name of junk) await b.eval(api('POST', 'api/v1/files/new-file', { path: 'Documents', name }));
        await b.open('?path=Documents', 4000);
        await b.open('health', 1500);
        await b.waitFor('.health-check:last-child .health-count:not(.pending)', 30000);
        await b.shot(OUT + 'library-health.png');
        const paths = junk.map((name) => 'Documents/' + name);
        await b.eval(api('POST', 'api/v1/files/delete', { paths, permanent: true }));
        await b.close();
    },
    async savedSearch() {
        const b = await session();
        await b.open('?path=Photos&q=e%3Ajpg&sort=modified&desc=1', 3000);
        await b.searchOption('saveSearch');
        await b.shot(OUT + 'search-save.png');
        await b.eval(`(() => {
            const input = document.querySelector('sfe-search-link-dialog input[name="name"]');
            input.value = 'JPEG photos';
            input.dispatchEvent(new Event('input'));
            return 1;
        })()`);
        await b.click('button[type="submit"][form="search-link-form"]');
        await sleep(1200);
        await b.shot(OUT + 'saved-search.png', { x: 0, y: 60, width: 260, height: 220 });
        await b.eval(`fetch('api/v1/me/quick-links', { headers: { 'X-SFE-Request': '1' } }).then(r => r.json())
            .then(links => Promise.all(links.filter(l => l.query).map(l => fetch('api/v1/me/quick-links?id=' + l.id,
                { method: 'DELETE', headers: { 'X-SFE-Request': '1' } })))).then(() => 1)`);
        await b.close();
    },
    async searchBox() {
        const b = await session();
        // A folder: the library's root opens the dashboard, which has no search box.
        await b.open('?path=Photos');
        await b.realClick('input[aria-label="Search"]');
        await b.type('sunset');
        await b.key('Enter', 'Enter', 13);
        await sleep(2000);
        await b.open('?path=Photos');
        await b.realClick('input[aria-label="Search"]');
        await b.type('t:mo');
        await sleep(1200);
        await b.shot(OUT + 'search-tag-suggestions.png', { x: 0, y: 0, width: 1280, height: 420 });
        await b.eval(`(() => { const i = document.querySelector('input[aria-label="Search"]'); i.value = ''; i.dispatchEvent(new Event('input', { bubbles: true })); return 1; })()`);
        await sleep(1000);
        await b.shot(OUT + 'search-history.png', { x: 0, y: 0, width: 1280, height: 420 });
        await b.key('Escape', 'Escape', 27);
        await b.open('?path=Photos');
        await b.searchOption('searchSyntax');
        await b.shot(OUT + 'search-help.png');
        await b.close();
    },
    /**
     * The suggestions for a word typed (term names, tags, folders), the filter panel with its counts, and the panel as
     * a sheet on a phone.
     */
    async searchFilters() {
        const b = await session();
        // A folder: the library's root opens the dashboard.
        await b.open('?path=Photos');
        await b.realClick('input[aria-label="Search"]');
        await b.type('fa');
        await sleep(1500);
        await b.shot(OUT + 'search-suggestions.png', { x: 0, y: 0, width: 1280, height: 420 });
        await b.key('Escape', 'Escape', 27);
        await b.open('?path=Photos');
        await b.searchOption('searchFilters');
        await b.clickText('dialog.search-filters label.check', 'Photos');
        await b.clickText('dialog.search-filters button', 'Show counts');
        await sleep(1500);
        // The counts, at the end of the panel.
        await b.eval(`document.querySelector('dialog.search-filters .search-filters-counts').scrollIntoView(); 1`);
        await sleep(500);
        await b.shot(OUT + 'search-filters.png');
        await b.close();
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.open('?path=Photos');
        await phone.searchOption('searchFilters');
        await phone.shot(OUT + 'phone-search-filters.png');
        await phone.close();
    },
    async removeFromIndex() {
        const b = await session();
        await b.open('?path=Inbox');
        await b.clickTitle('Scanning, administration');
        await b.clickText('[role=menu] button, [role=menuitem]', 'Remove from index');
        await sleep(1500);
        await b.shot(OUT + 'remove-from-index.png');
        await b.close();
    },
    /**
     * A folder nobody may change: the space's Files read-only switch turned on for the shot (Local mode signs in
     * administrators only), the Read only chip and its hint under it; the switch put back after.
     */
    async 'read-only'() {
        const b = await session();
        await b.goto(BASE, 1500);
        const putBack = await filesReadOnly(b);
        await b.open('?path=Photos');
        // A hint (title) isn't drawn in a screenshot: it is shown as the browser would, under the chip.
        await b.eval(`(() => {
            const chip = document.querySelector('.read-only-chip');
            const r = chip.getBoundingClientRect();
            const tip = document.createElement('div');
            tip.textContent = chip.title;
            tip.style.cssText = 'position:fixed;z-index:9999;padding:4px 8px;font:12px system-ui;color:#222;background:#f5f5f5;border:1px solid #999;box-shadow:0 2px 4px #0005';
            tip.style.left = r.left + 'px';
            tip.style.top = (r.bottom + 6) + 'px';
            document.body.append(tip);
            return 1;
        })()`);
        await sleep(300);
        await b.shot(OUT + 'read-only-folder.png');
        await putBack();
        await b.close();
    },
    /** Folders kept out of scans and previews: the chips in the listing, then the dialog; put back after. */
    async exclusions() {
        const b = await session();
        await b.goto(BASE, 1500);
        await b.eval(api('PUT', 'api/v1/index/exclusions', { path: 'Inbox', scan: true }));
        await b.eval(api('PUT', 'api/v1/index/exclusions', { path: 'Music', trickplay: true, thumbnails: true }));
        await b.open('?path=');
        await b.shot(OUT + 'excluded-folders.png');
        await b.open('?path=Inbox');
        await b.clickTitle('Kept out of scans');
        await sleep(800);
        await b.shot(OUT + 'folder-exclusions.png');
        const page = await session({ height: 900 });
        await page.open(admin('scanning', 'exclusions'), 3000);
        await page.shot(OUT + 'admin-scanning-exclusions.png');
        await page.close();
        await b.eval(api('PUT', 'api/v1/index/exclusions', { path: 'Inbox', scan: false }));
        await b.eval(api('PUT', 'api/v1/index/exclusions', { path: 'Music', trickplay: false, thumbnails: false }));
        await b.close();
    },
    async history() {
        const b = await session();
        await b.eval(`localStorage.setItem('sfe.searchHistory', JSON.stringify(['t:beach -t:sea', 'd:>5s e:webm', 'sunset', 'r:hr', '*2024 lighthouse'])); 1`);
        await b.open('?path=');
        await b.realClick('input[aria-label="Search"]');
        await sleep(1200);
        await b.shot(OUT + 'search-history.png', { x: 0, y: 0, width: 1280, height: 420 });
        await b.close();
    },
    async runLog() {
        const b = await session({ height: 900 });
        await b.open(admin('tasks', 'history'));
        await b.eval(`[...document.querySelectorAll('button.task-run-head')][1].click(); 1`);
        await sleep(1500);
        await mask(b);
        await b.shot(OUT + 'task-run-log.png');
        await b.close();
    },
    async dialogs() {
        const b = await session({ height: 900 });
        await b.open(admin('tags', 'list'));
        await b.clickTitle('Edit the tag “Sea”');
        await b.shot(OUT + 'tag-editor.png');
        await b.open(admin('access', 'spaces'));
        await b.click('button.space-card');
        await sleep(1500);
        await mask(b);
        await b.shot(OUT + 'admin-access-space.png');
        await b.clickTitle('Rename the space');
        await mask(b);
        await b.shot(OUT + 'space-editor.png');
        await b.open(admin('access', 'folders'), 2000);
        await b.clickTitle('Show who may see and change Documents');
        await sleep(800);
        await mask(b);
        await b.shot(OUT + 'folder-access.png');
        await b.open(admin('access', 'groups'), 2000);
        await b.clickTitle('Change what Users may do');
        await sleep(800);
        await b.shot(OUT + 'group-editor.png');
        await b.open(admin('access', 'accounts'), 2000);
        await b.clickTitle('Change sam');
        await b.shot(OUT + 'account-editor.png');
        await b.open(admin('access', 'spaces'));
        await b.clickTitle('Create a space on a folder');
        await sleep(1200);
        await mask(b);
        await b.shot(OUT + 'space-new.png');
        await b.open(admin('tasks', 'schedules'));
        await b.clickTitle('Add a schedule');
        await sleep(1500);
        await b.shot(OUT + 'schedule-form.png');
        await b.open(admin('tasks', 'history'));
        await b.eval(`[...document.querySelectorAll('button.task-run-head')][1].click(); 1`);
        await sleep(1500);
        await mask(b);
        await b.shot(OUT + 'task-run-log.png');
        await b.close();
    },
    async options() {
        const b = await session();
        await b.open('?path=');
        const toggle = on => b.eval(`(async () => {
            const h = { 'Content-Type': 'application/json', 'X-SFE-Request': '1' };
            const view = await (await fetch('api/v1/settings?level=tenant')).json();
            const values = view.values;
            values.browse.copyPaths = ${on}; values.browse.resolutionMark = ${on};
            const r = await fetch('api/v1/settings?level=tenant', { method: 'PUT', headers: h, body: JSON.stringify(values) });
            return r.status + ' ' + (r.ok ? '' : await r.text());
        })()`);
        console.log(await toggle(true));
        await b.open('?path=Photos%2F2025%20Mountains');
        await b.hover('.files > *:nth-child(2)');
        await sleep(800);
        await mask(b);
        await b.shot(OUT + 'library-marks-copy-paths.png');
        console.log(await toggle(false));
        await b.close();
    },
    async phone() {
        const b = await session({ width: 390, height: 844, mobile: true });
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        await b.shot(OUT + 'phone-library.png');
        await b.eval('window.scrollTo(0, 700); 1');
        await sleep(1500);
        await b.shot(OUT + 'phone-scrolled.png');
        // The list layout on a phone: the name on its own line, type · size · resolution under it.
        await b.eval("localStorage.setItem('sfe.view', 'list'); 1");
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        await b.shot(OUT + 'phone-list.png');
        await b.eval("localStorage.removeItem('sfe.view'); 1");
        await b.open('admin');
        await b.shot(OUT + 'phone-admin.png');
        await b.open(admin('tracking', 'missing'));
        await b.shot(OUT + 'phone-admin-section.png');
        // The item menu as a sheet at the bottom, from an item's ⋮ button.
        await b.open('?path=Photos');
        await b.eval(`document.querySelector('.folder-item[data-path="Photos/2024 Beach trip"] .item-menu-button').click(); 1`);
        await sleep(800);
        await b.shot(OUT + 'phone-item-menu.png');
        // The folder's actions: one "⋯" beside the breadcrumbs, its menu as a sheet.
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        await b.click('.location-more');
        await sleep(800);
        await b.shot(OUT + 'phone-folder-menu.png');
        await b.close();
    },
    async batchRename() {
        const b = await session();
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        for (const name of ['Dunes', 'Harbour', 'Night swim'])
            await b.realClick(`input[aria-label="Select “${name}.jpg”"]`);
        await sleep(400);
        await b.selectionMore('rename');
        await b.eval(`(() => {
            document.querySelector('sfe-batch-rename-dialog input[value="number"]').click();
            return 1;
        })()`);
        await sleep(300);
        await b.eval(`(() => {
            const input = document.querySelector('sfe-batch-rename-dialog input[name="pattern"]');
            input.value = 'Beach trip ##';
            input.dispatchEvent(new Event('input'));
            return 1;
        })()`);
        await sleep(600);
        await b.shot(OUT + 'batch-rename-dialog.png');
        await b.close();
    },
    async light() {
        const b = await session({ colorScheme: 'light' });
        await b.eval(`localStorage.setItem('sfe.theme', 'light'); 1`);
        await b.open('?path=Photos');
        await b.shot(OUT + 'library-light.png');
        await b.close();
    },
    async uploads() {
        const b = await session();
        const call = (method, url, body) => `fetch('${url}', { method: '${method}', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: ${body ? `JSON.stringify(${JSON.stringify(body)})` : 'undefined'} }).then(r => r.status === 204 ? null : r.json())`;
        await b.open('?path=Photos');
        // Three pictures dropped from the computer onto the page, one of them with a name already taken there.
        await b.eval(`(() => {
            const data = new DataTransfer();
            const bytes = n => new Uint8Array(n).map((_, i) => i % 251);
            data.items.add(new File([bytes(3_500_000)], 'Sunrise.jpg', { type: 'image/jpeg' }));
            data.items.add(new File([bytes(2_400_000)], 'Harbour at night.jpg', { type: 'image/jpeg' }));
            data.items.add(new File([bytes(1_800_000)], 'Old town.jpg', { type: 'image/jpeg' }));
            const page = document.querySelector('main.page');
            page.dispatchEvent(new DragEvent('dragover', { dataTransfer: data, bubbles: true, cancelable: true }));
            page.dispatchEvent(new DragEvent('drop', { dataTransfer: data, bubbles: true, cancelable: true }));
            return 1;
        })()`);
        await sleep(2500);
        await b.shot(OUT + 'upload-panel.png');
        await b.clickTitle("Don't upload this one");
        await sleep(1500);
        await b.eval(call('POST', 'api/v1/files/delete', { paths: ['Photos/Harbour at night.jpg', 'Photos/Old town.jpg'], permanent: true }));
        // An upload cut off halfway, for the administration's list.
        const started = await b.eval(call('POST', 'api/v1/files/uploads', { target: 'Videos', name: 'Holiday 2025.webm', size: 48_000_000, modified: null }));
        await b.eval(`fetch('api/v1/files/uploads/${started.id}?offset=0', { method: 'PUT', headers: { 'Content-Type': 'application/octet-stream', 'X-SFE-Request': '1' }, body: new Uint8Array(8_388_608) }).then(r => r.status)`);
        await b.close();
        const a = await session({ height: 900 });
        await a.open(admin('files', 'uploads'), 3000);
        await a.shot(OUT + 'admin-files-uploads.png');
        await a.eval(call('DELETE', `api/v1/files/uploads/${started.id}`));
        await a.close();
    },
    /**
     * A folder being copied (written as name.sfe-partial, shown under its own name with its progress): a folder of many
     * small files put straight into the sample library (`SFE_LIBRARY`, set by run.mjs) so that the copy lasts a few
     * seconds, copied through the API, shot once the bar shows, then the copy cancelled (nothing of it stays) and the
     * folder removed.
     */
    async partial() {
        const source = path.join(process.env.SFE_LIBRARY, 'Documents', 'Camera roll');
        fs.mkdirSync(source, { recursive: true });
        const content = Buffer.alloc(32 << 10, 7);
        for (let n = 1; n <= 8000; n++) fs.writeFileSync(path.join(source, `IMG_${String(n).padStart(4, '0')}.jpg`), content);
        try {
            const b = await session();
            await b.open('?path=Inbox');
            await b.clickTitle('Show the items as a list');
            const job = await b.eval(`fetch('api/v1/files/jobs', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: JSON.stringify({ kind: 'copy', paths: ['Documents/Camera roll'], target: 'Inbox' }) }).then(r => r.json()).then(j => j.id)`);
            await b.waitFor('.write-progress');
            await sleep(1200);
            const row = await b.rect('.partial');
            await b.shot(OUT + 'partial-file.png', { x: 0, y: Math.max(0, row.y - 100), width: 1280, height: 220 });
            await b.eval(`fetch('api/v1/files/jobs/${job}/cancel', { method: 'POST', headers: { 'X-SFE-Request': '1' } }).then(r => r.status)`);
            await sleep(1500);
            await b.clickTitle('Show the items as a grid');
            await b.close();
        } finally {
            // Retried: the app may still hold a file of it (EPERM on Windows) for a moment after the copy stops.
            fs.rmSync(source, { recursive: true, force: true, maxRetries: 20, retryDelay: 500 });
        }
    },
    async files() {
        const b = await session();
        await b.open('?path=Photos');
        // A folder's menu, opened by a right click on its card.
        const card = await b.rect('.folder-item[data-path="Photos/2024 Beach trip"] a.folder');
        const x = card.x + card.width / 2, y = card.y + card.height / 3;
        await b.mouse('mouseMoved', x, y);
        await b.mouse('mousePressed', x, y, { button: 'right' });
        await b.mouse('mouseReleased', x, y, { button: 'right' });
        await sleep(600);
        await b.shot(OUT + 'item-menu.png');
        await b.clickTitle('Give “2024 Beach trip” another name');
        await sleep(600);
        await b.shot(OUT + 'rename-dialog.png');
        await b.key('Escape', 'Escape', 27);
        await sleep(400);
        await b.click('section.location .location-new');
        await sleep(400);
        await b.entry('newFolder');
        await b.shot(OUT + 'new-folder-dialog.png');
        await b.key('Escape', 'Escape', 27);
        await sleep(400);
        // The folder listed's menu: a right click on the listing's background (here, its counts).
        const summary = await b.rect('.location-bar .summary');
        await b.mouse('mouseMoved', summary.x + 10, summary.y + summary.height / 2);
        await b.mouse('mousePressed', summary.x + 10, summary.y + summary.height / 2, { button: 'right' });
        await b.mouse('mouseReleased', summary.x + 10, summary.y + summary.height / 2, { button: 'right' });
        await sleep(600);
        await b.shot(OUT + 'background-menu.png');
        await b.key('Escape', 'Escape', 27);
        await sleep(400);
        // A folder and a file selected: the bar counts both and offers what applies.
        await b.realClick('.folder-item[data-path="Photos/2025 Mountains"] .select-box input');
        await b.realClick('input[aria-label="Select “Sunrise.jpg”"]');
        await sleep(600);
        await b.shot(OUT + 'selection-folders.png');
        // Move: the folder picker, from the selection bar.
        await b.click('.selection-bar .selection-move');
        await sleep(1000);
        await b.clickTitle('Open “Family”');
        await sleep(1000);
        await b.shot(OUT + 'move-dialog.png');
        // New folder in the picker: the field named, not created (the library stays as it was).
        await b.clickTitle('Make a new folder in');
        await b.type('2026');
        await sleep(400);
        await b.shot(OUT + 'move-new-folder.png');
        await b.key('Escape', 'Escape', 27);
        await sleep(300);
        await b.key('Escape', 'Escape', 27);
        await sleep(400);
        // Deleted to the trash (the selection), then put back below so that the other scenes find them.
        await b.click('.selection-bar .selection-delete');
        await sleep(200);
        await sleep(600);
        await b.shot(OUT + 'delete-dialog.png');
        await b.eval(`[...document.querySelectorAll('sfe-delete-dialog button')].find(x => x.textContent.trim() === 'Delete').click(); 1`);
        await sleep(1500);
        // The sidebar's Trash link, told by the change feed: the full icon and the number of items.
        await b.eval(`document.querySelector('.sidebar-footer').scrollIntoView({ block: 'end' }); 1`);
        await sleep(300);
        const footer = await b.rect('.sidebar-footer');
        await b.shot(OUT + 'sidebar-trash.png', { x: 0, y: footer.y - 12, width: 250, height: footer.height + 24 });
        await b.close();
        const a = await session({ height: 900 });
        await a.open(admin('files', 'trash'), 3000);
        await a.shot(OUT + 'admin-files-trash.png');
        for (let i = 0; i < 2; i++) {
            await a.eval(`document.querySelector('.trash-section button[title^="Put it back"]')?.click(); 1`);
            await sleep(1500);
        }
        await a.open(admin('files', 'settings'), 3000);
        await a.shot(OUT + 'admin-files.png');
        await a.close();
        await operations();
    },
    /**
     * A folder meeting a folder of its name: "2024 Beach trip" copied into Inbox twice, the second copy asking with
     * Merge; then Skip, and the first copy deleted so that the library stays as it was.
     */
    async merge() {
        const b = await session();
        const post = (url, body) => `fetch('${url}', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: JSON.stringify(${JSON.stringify(body)}) }).then(r => r.status)`;
        const copy = { kind: 'copy', paths: ['Photos/2024 Beach trip'], target: 'Inbox' };
        await b.open('?path=Inbox');
        await b.eval(post('api/v1/files/jobs', copy));
        await sleep(3000);
        await b.eval(post('api/v1/files/jobs', copy));
        await b.open('?path=Inbox', 3000);
        await b.shot(OUT + 'merge-folders.png');
        await b.clickTitle('Leave this one out');
        await sleep(1000);
        await b.eval(post('api/v1/files/delete', { paths: ['Inbox/2024 Beach trip'], permanent: true }));
        await b.close();
    },
    /**
     * Previous versions: a new text file saved over twice (two editing sessions), its Previous versions… opened from
     * its menu; then the file and its versions deleted for good, so that the library and the trash stay as they were.
     */
    async versions() {
        const b = await session();
        const file = 'Documents/Shopping list.txt';
        const query = `path=${encodeURIComponent(file)}`;
        const save = (text, session) => api('PUT', `api/v1/files/text?${query}`, { text, encoding: 'utf-8', lineEnding: 'lf', session })
            .replace("'X-SFE-Request': '1'", "'X-SFE-Request': '1', 'If-Match': '*'");
        await b.open('?path=Documents');
        await b.eval(api('POST', 'api/v1/files/new-file', { path: 'Documents', name: 'Shopping list.txt' }));
        // A version is kept once per editing session: names of this run's own, or a second run keeps none.
        const run = Date.now();
        await b.eval(save('Bread\nCheese\n', `docs-${run}-1`));
        await sleep(1500);
        await b.eval(save('Bread\nCheese\nApples\n', `docs-${run}-2`));
        await sleep(1500);
        await b.eval(save('Bread\nCheese\nApples\nTea\n', `docs-${run}-3`));
        // A new file's empty content may be kept as a version too: not worth showing (removed below).
        const listed = `fetch('api/v1/files/versions?${query}').then(r => r.json()).then(v => v.items)`;
        const versions = `${listed}.then(items => items.map(i => i.id))`;
        // The contents before the second and third saves, at least; slower in a full run, so waited for.
        let kept = [];
        for (let i = 0; i < 40 && kept.length < 2; i++, await sleep(250)) kept = await b.eval(listed);
        if (kept.length < 2) throw new Error(`only ${kept.length} versions of ${file} were kept`);
        for (const empty of kept.filter(version => version.size === 0))
            await b.eval(api('DELETE', `api/v1/files/trash/${empty.id}`));
        await b.open('?path=Documents', 2000);
        await b.eval(`document.querySelector('[data-path="${file}"]').scrollIntoView({ block: 'center' }); 1`);
        await sleep(500);
        const box = await b.rect(`[data-path="${file}"]`);
        const x = box.x + box.width / 2, y = box.y + box.height / 3;
        await b.mouse('mouseMoved', x, y);
        await b.mouse('mousePressed', x, y, { button: 'right' });
        await b.mouse('mouseReleased', x, y, { button: 'right' });
        await sleep(500);
        await b.click('.item-menu [data-entry="versions"]');
        await sleep(1500);
        await b.shot(OUT + 'previous-versions.png');
        for (const id of await b.eval(versions)) await b.eval(api('DELETE', `api/v1/files/trash/${id}`));
        await b.eval(api('POST', 'api/v1/files/delete', { paths: [file], permanent: true }));
        await b.close();
    },
    async properties() {
        const b = await session();
        /** Right click on the item `selector`, then Properties in its menu. */
        const properties = async selector => {
            // In view first: a click below the window lands on the listing's background (the folder's menu).
            await b.eval(`document.querySelector(${JSON.stringify(selector)}).scrollIntoView({ block: 'center' }); 1`);
            await sleep(400);
            const box = await b.rect(selector);
            const x = box.x + box.width / 2, y = box.y + box.height / 3;
            await b.mouse('mouseMoved', x, y);
            await b.mouse('mousePressed', x, y, { button: 'right' });
            await b.mouse('mouseReleased', x, y, { button: 'right' });
            await sleep(500);
            await b.eval(`document.querySelector('.item-menu [data-entry="properties"]').click(); 1`);
            await sleep(1500);
        };
        // A picture, with its checksum.
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        await properties('[data-path="Photos/2024 Beach trip/Dunes.jpg"]');
        await b.eval(`document.querySelector('sfe-properties-dialog .checksum-button').click(); 1`);
        await sleep(2000);
        // The Access section pushes the checksum down: shown in the sheet's scrolled body.
        await b.eval(`document.querySelector('sfe-properties-dialog .properties-checksum').scrollIntoView({ block: 'nearest' }); 1`);
        await sleep(300);
        await b.shot(OUT + 'properties-file.png');
        await b.key('Escape', 'Escape', 27);
        await sleep(400);
        // A folder: what the index knows, then counted on the disk.
        await b.open('?path=Photos');
        await properties('.folder-item[data-path="Photos/2024 Beach trip"] a.folder');
        await b.eval(`document.querySelector('sfe-properties-dialog .count-button').click(); 1`);
        await sleep(2000);
        await b.shot(OUT + 'properties-folder.png');
        await b.key('Escape', 'Escape', 27);
        await sleep(400);
        // The Access section of a file in a space whose files are read-only (switched on for the shot).
        const putBack = await filesReadOnly(b);
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        await properties('[data-path="Photos/2024 Beach trip/Dunes.jpg"]');
        await b.eval(`document.querySelector('sfe-properties-dialog .properties-access').scrollIntoView({ block: 'nearest' }); 1`);
        await sleep(400);
        await b.shot(OUT + 'properties-access.png');
        await putBack();
        await b.key('Escape', 'Escape', 27);
        await sleep(400);
        // The details read from a photo: the committed sample with EXIF, GPS and XMP, put in for the shot only.
        const tram = path.join(process.env.SFE_LIBRARY, 'Photos', 'Tram.jpg');
        fs.copyFileSync(fileURLToPath(new URL('../../../tests/samples/photos/exif-gps-xmp.jpg', import.meta.url)), tram);
        try {
            await b.open('?path=Photos');
            await sleep(1000);
            await properties('[data-path="Photos/Tram.jpg"]');
            await b.eval(`document.querySelector('sfe-properties-dialog .photo-details').scrollIntoView({ block: 'nearest' }); 1`);
            await sleep(400);
            await b.shot(OUT + 'properties-photo.png');
        } finally {
            fs.rmSync(tram, { force: true });
        }
        await b.close();
    },
    /** The details panel beside the listing, a photo selected (its heart, stars, tags and photo details). */
    async details() {
        const b = await session();
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        await b.eval(`localStorage.setItem('sfe.details', 'open'); localStorage.removeItem('sfe.details.width'); 1`);
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        await b.hover('[data-path="Photos/2024 Beach trip/Dunes.jpg"]');
        await sleep(300);
        await b.eval(`document.querySelector('[data-path="Photos/2024 Beach trip/Dunes.jpg"] .select-box').click(); 1`);
        await sleep(2500);
        await b.shot(OUT + 'details-panel.png');
        await b.eval(`localStorage.removeItem('sfe.details'); 1`);
        await b.close();
    },
    /**
     * A photo's description: in the details panel, then in its strip under the viewer, opened. Taken away after, so
     * the details scene shows the photo without one.
     */
    async descriptions() {
        const photo = 'Photos/2024 Beach trip/Dunes.jpg';
        const text =
            'The dunes behind the beach, on our **last morning** there.\n\n' +
            'We walked up from the campsite before breakfast. The path starts at the car park, past the lifeguard hut.';
        const b = await session();
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        await b.eval(api('PUT', 'api/v1/file-notes', { path: photo, text }));
        await b.eval(`localStorage.setItem('sfe.details', 'open'); localStorage.setItem('sfe.viewer.note', 'open'); 1`);
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        await b.hover(`[data-path="${photo}"]`);
        await sleep(300);
        await b.eval(`document.querySelector('[data-path="${photo}"] .select-box').click(); 1`);
        await sleep(2500);
        await b.shot(OUT + 'description-panel.png');
        await b.eval(`localStorage.removeItem('sfe.details'); 1`);
        await b.open('?path=Photos%2F2024%20Beach%20trip');
        await b.eval(`document.querySelector('[data-path="${photo}"] .item-link').click(); 1`);
        await sleep(2500);
        await b.shot(OUT + 'description-viewer.png');
        await b.key('Escape', 'Escape', 27);
        await b.eval(`localStorage.removeItem('sfe.viewer.note'); 1`);
        await b.eval(api('PUT', 'api/v1/file-notes', { path: photo, text: '' }));
        await b.close();
    },
    /**
     * The timeline of Photos (the sample photos given dates taken): months, days, the scrubber with its bubble; on a
     * phone, the thumb dragged. The view is this browser's choice (`sfe.view`), set before the page opens.
     */
    async timeline() {
        const b = await session();
        await b.open('?path=Photos');
        await datedPhotos(b);
        await b.eval(`localStorage.setItem('sfe.view', 'timeline'); 1`);
        await b.open('?path=Photos', 4000);
        const bar = await b.rect('sfe-timeline-scrubber');
        await b.mouse('mouseMoved', bar.x + bar.width / 2, bar.y + bar.height * 0.3);
        await sleep(600);
        await b.shot(OUT + 'timeline.png');
        await b.close();
        const phone = await session({ width: 390, height: 844, mobile: true });
        await phone.eval(`localStorage.setItem('sfe.view', 'timeline'); 1`);
        await phone.open('?path=Photos', 4000);
        await phone.shot(OUT + 'phone-timeline.png');
        await phone.close();
    },
    /**
     * Branding (branding.md): a server name, an accent colour, a logo and a sign-in picture drawn on a canvas and sent
     * as PNG; the Branding page (server level) and the sign-in page with them. Everything is reset after, for the
     * other scenes.
     */
    async branding() {
        const b = await session({ height: 900 });
        const settings = { 'branding.name': 'Family media', 'branding.accent': '#2f6fe0' };
        await b.eval(api('PATCH', 'api/v1/settings?level=server', { values: settings }));
        // A logo (a blue tile with a white house) and a picture (an evening sky over hills), sent as the admin page does.
        await b.eval(`(async () => {
            const send = (kind, canvas) => new Promise(done => canvas.toBlob(blob => fetch('api/v1/branding/' + kind,
                { method: 'PUT', headers: { 'X-SFE-Request': '1' }, body: blob }).then(r => done(r.status)), 'image/png'));
            const logo = document.createElement('canvas');
            logo.width = logo.height = 128;
            let g = logo.getContext('2d');
            g.fillStyle = '#2f6fe0';
            g.beginPath(); g.roundRect(0, 0, 128, 128, 28); g.fill();
            g.fillStyle = '#ffffff';
            g.beginPath(); g.moveTo(64, 26); g.lineTo(108, 64); g.lineTo(96, 64); g.lineTo(96, 102); g.lineTo(32, 102);
            g.lineTo(32, 64); g.lineTo(20, 64); g.closePath(); g.fill();
            const sky = document.createElement('canvas');
            sky.width = 1600; sky.height = 1000;
            g = sky.getContext('2d');
            const fade = g.createLinearGradient(0, 0, 0, 1000);
            fade.addColorStop(0, '#1b2a4a'); fade.addColorStop(0.55, '#c86b4a'); fade.addColorStop(1, '#f2c27b');
            g.fillStyle = fade; g.fillRect(0, 0, 1600, 1000);
            for (const [y, colour] of [[720, '#3a3550'], [820, '#2a2638'], [920, '#1c1a26']]) {
                g.fillStyle = colour; g.beginPath(); g.moveTo(0, 1000);
                for (let x = 0; x <= 1600; x += 40) g.lineTo(x, y - 90 * Math.sin(x / 260 + y));
                g.lineTo(1600, 1000); g.fill();
            }
            return [await send('logo', logo), await send('background', sky)].join();
        })()`);
        await b.eval(`localStorage.setItem('sfe.settings.level', 'server'); 1`);
        await b.open(admin('interface', 'branding'), 3000);
        await b.shot(OUT + 'admin-interface-branding.png');
        await b.close();
        const visitor = await session({ user: null });
        await visitor.goto(BASE + 'login', 2500);
        await visitor.shot(OUT + 'login-branding.png');
        await visitor.close();
        const reset = await session();
        await reset.eval(api('PATCH', 'api/v1/settings?level=server', { values: { 'branding.name': null, 'branding.accent': null } }));
        await reset.eval(api('DELETE', 'api/v1/branding/logo'));
        await reset.eval(api('DELETE', 'api/v1/branding/background'));
        await reset.eval(`localStorage.removeItem('sfe.branding'); localStorage.removeItem('sfe.settings.level'); 1`);
        await reset.close();
    },
    async admin() {
        const b = await session({ height: 900 });
        const pages = [
            ['interface', 'appearance'], ['interface', 'browsing'], ['interface', 'search'], ['playback', 'player'], ['playback', 'streaming'],
            ['scanning', 'skipped'], ['scanning', 'fileTypes'], ['scanning', 'indexing'],
            ['tags', 'list'], ['tags', 'settings'],
            ['tracking', 'duplicates'], ['tracking', 'similar'], ['tracking', 'pictures'], ['tracking', 'missing'], ['tracking', 'settings'], ['keepAlive', 'settings'],
            ['thumbnails'], ['trickplay', 'activity'], ['trickplay', 'settings'], ['editor'],
            ['access', 'spaces'], ['access', 'accounts'], ['access', 'groups'], ['access', 'visitors'],
            ['tasks', 'tasks'], ['tasks', 'settings'],
            ['system'], ['system', 'maintenance'], ['account', 'preferences'], ['account', 'password'],
        ];
        for (const [section, page] of pages) {
            await b.open(admin(section, page), 3000);
            await mask(b);
            await b.shot(OUT + `admin-${section}${page ? '-' + page : ''}.png`);
        }
        // Keep alive's status after a ping (the sample library is local: "Not on a network share").
        await b.open(admin('keepAlive', 'status'), 3000);
        await b.clickTitle('Ping the library folder now');
        await sleep(1000);
        await b.shot(OUT + 'admin-keepAlive-status.png');
        // The overview of the sections, which /admin opens on.
        await b.open('admin', 3000);
        await b.shot(OUT + 'admin-overview.png');
        // The getting-started checklist at its top (the seed made a group and accounts: some items are ticked).
        const list = await b.rect('.getting-started');
        await b.shot(OUT + 'admin-getting-started.png', { x: list.x - 8, y: list.y - 8, width: list.width + 16, height: list.height + 16 });
        await b.close();
    },
    /**
     * Connections with a Dropbox app key set (none can be made here: no Dropbox account): the setup page with the
     * return address (made neutral), My account › Connections and the add dialog. The key is cleared afterwards.
     */
    async connections() {
        const b = await session({ height: 900 });
        const appKey = key => `fetch('api/v1/settings?level=server', { method: 'PATCH', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: JSON.stringify({ values: { 'connections.dropbox.appKey': ${JSON.stringify(key)} } }) }).then(r => r.status)`;
        const neutral = `(() => { for (const i of document.querySelectorAll('[data-return-address]')) i.value = 'https://files.example.org' + new URL(i.value).pathname; return 1; })()`;
        await b.goto(BASE, 1500);
        await b.eval(appKey('docsappkey123'));
        await b.open(admin('connections', 'setup'), 3000);
        await b.eval(neutral);
        await b.shot(OUT + 'admin-connections-setup.png');
        // Google Drive's tab with a client ID and no secret yet (the guide's step 4), then Dropbox's open again:
        // the tab open is kept across reloads.
        const clientId = id => `fetch('api/v1/settings?level=server', { method: 'PATCH', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: JSON.stringify({ values: { 'connections.google-drive.clientId': ${JSON.stringify(id)} } }) }).then(r => r.status)`;
        await b.eval(clientId('123456789012-docs.apps.googleusercontent.com'));
        await b.open(admin('connections', 'setup'), 3000);
        await b.click('[data-tab="google-drive"]');
        await sleep(800);
        await b.eval(neutral);
        await b.shot(OUT + 'admin-connections-google-drive.png');
        await b.click('[data-tab="dropbox"]');
        await sleep(300);
        await b.eval(clientId(null));
        await b.open(admin('connections', 'settings'), 3000);
        // The kinds and levels ticked, on the server's level (the settings of connections are the whole server's).
        await b.eval(`document.getElementById('settings-level-server').click(); 1`);
        await sleep(1500);
        await b.shot(OUT + 'admin-connections-settings.png');
        await b.open(admin('account', 'connections'), 3000);
        await b.shot(OUT + 'admin-account-connections.png');
        await b.clickTitle('Sign in to a storage and add it');
        await sleep(800);
        await b.shot(OUT + 'connections-add.png');
        // WebDAV picked: the address, user name and password it asks (nothing is called before Continue).
        await b.eval(`(() => { const kind = document.querySelector('[data-kind]'); kind.value = 'webdav';
            kind.dispatchEvent(new Event('change')); return 1; })()`);
        await sleep(400);
        await b.eval(`(() => {
            const set = (selector, v) => { const input = document.querySelector(selector);
                input.value = v; input.dispatchEvent(new Event('input')); };
            set('[data-name]', 'Home NAS');
            set('[data-field=address]', 'https://nas.example/remote.php/dav/files/ann/');
            set('[data-field=name]', 'ann');
            set('[data-field=password]', 'secret');
            return 1; })()`);
        await sleep(300);
        await b.shot(OUT + 'connections-add-webdav.png');
        // Nextcloud picked: the server's address, the user name and an app password.
        await b.eval(`(() => { const kind = document.querySelector('[data-kind]'); kind.value = 'nextcloud';
            kind.dispatchEvent(new Event('change')); return 1; })()`);
        await sleep(400);
        await b.eval(`(() => {
            const set = (selector, v) => { const input = document.querySelector(selector);
                input.value = v; input.dispatchEvent(new Event('input')); };
            set('[data-name]', 'Family cloud');
            set('[data-field=address]', 'https://cloud.example');
            set('[data-field=name]', 'ann');
            set('[data-field=password]', 'abcde-fghij-klmno-pqrst-uvwxy');
            return 1; })()`);
        await sleep(300);
        await b.shot(OUT + 'connections-add-nextcloud.png');
        // SFTP picked: the server, user name, password and the server's key (asked back after the first try).
        await b.eval(`(() => { const kind = document.querySelector('[data-kind]'); kind.value = 'sftp';
            kind.dispatchEvent(new Event('change')); return 1; })()`);
        await sleep(400);
        await b.eval(`(() => {
            const set = (selector, v) => { const input = document.querySelector(selector);
                input.value = v; input.dispatchEvent(new Event('input')); };
            set('[data-name]', 'Home NAS');
            set('[data-field=address]', 'nas.example:2222/volume1/Photos');
            set('[data-field=name]', 'ann');
            set('[data-field=password]', 'secret');
            set('[data-field=hostKey]', 'SHA256:q4Tm0dHk8x2Yb7cE9fLwR1sVnJ3pZaUoGiK5eD6yXhQ');
            return 1; })()`);
        await sleep(300);
        await b.shot(OUT + 'connections-add-sftp.png');
        // FTP picked: the server, user name, password, the certificate (asked back when not trusted), Plain FTP.
        await b.eval(`(() => { const kind = document.querySelector('[data-kind]'); kind.value = 'ftp';
            kind.dispatchEvent(new Event('change')); return 1; })()`);
        await sleep(400);
        await b.eval(`(() => {
            const set = (selector, v) => { const input = document.querySelector(selector);
                input.value = v; input.dispatchEvent(new Event('input')); };
            set('[data-name]', 'Office NAS');
            set('[data-field=address]', 'nas.example/Shared');
            set('[data-field=name]', 'ann');
            set('[data-field=password]', 'secret');
            set('[data-field=certificate]', 'SHA256:3F:A2:7C:91:0B:5E:D4:68:2A:F0:13:9C:E7:45:B8:06:'
                + '71:CD:22:9F:A4:5B:E0:13:8D:7E:66:F2:0C:B9:41:D5');
            return 1; })()`);
        await sleep(300);
        await b.shot(OUT + 'connections-add-ftp.png');
        // S3-compatible picked: the service's address, the region, the bucket and an access key.
        await b.eval(`(() => { const kind = document.querySelector('[data-kind]'); kind.value = 's3';
            kind.dispatchEvent(new Event('change')); return 1; })()`);
        await sleep(400);
        await b.eval(`(() => {
            const set = (selector, v) => { const input = document.querySelector(selector);
                input.value = v; input.dispatchEvent(new Event('input')); };
            set('[data-name]', 'Photo archive');
            set('[data-root]', '/Archive');
            set('[data-field=address]', 'https://s3.eu-central-003.backblazeb2.com');
            set('[data-field=region]', 'eu-central-003');
            set('[data-field=bucket]', 'family-photos');
            set('[data-field=accessKey]', '003a1b2c3d4e5f60000000001');
            set('[data-field=secretKey]', 'secret');
            return 1; })()`);
        await sleep(300);
        await b.shot(OUT + 'connections-add-s3.png');
        await b.eval(appKey(null));
        await b.close();
    },
    async adminSearch() {
        const b = await session({ height: 900 });
        await b.open('admin', 3000);
        await b.eval(`document.querySelector('.admin-search input').focus(); 1`);
        await b.type('high resolution');
        await sleep(600);
        // The second one found opened: its setting is brought into view and flashes.
        await b.eval(`document.querySelectorAll('.admin-search-results a')[1].click(); 1`);
        await sleep(700);
        await b.shot(OUT + 'admin-search.png');
        await b.close();
    },
    async logs() {
        const b = await session({ height: 900 });
        // A wrong password, logged as a security warning (the session stays: a failed sign-in changes no cookie).
        await b.eval(api('POST', 'api/v1/session/login', { userName: 'sam', password: 'not-sams-password' }));
        await sleep(2500);
        await b.open(admin('logs'), 2500);
        await mask(b);
        await b.shot(OUT + 'admin-logs.png');
        // Warnings, security warnings and errors only, the first one opened (on its error when it has one).
        await b.eval(`[...document.querySelectorAll('.logs-level-chip')].filter(l => /Warning|warning|Error/.test(l.textContent)).forEach(l => l.querySelector('input').click()); 1`);
        await sleep(1500);
        await b.eval(`(document.querySelector('.log-entry.level-error .log-entry-head') ?? document.querySelector('.log-entry-head'))?.click(); 1`);
        await sleep(800);
        await mask(b);
        await b.shot(OUT + 'admin-logs-problems.png');
        await b.open(admin('logs', 'settings'), 2000);
        // Both settings are the whole server's: shown on its tab.
        await b.eval(`document.querySelector('#settings-level-server').click(); 1`);
        await sleep(1200);
        await b.shot(OUT + 'admin-logs-settings.png');
        await b.close();
    },
    async installation() {
        const b = await session({ height: 900 });
        await b.open(admin('system', 'installation'), 2000);
        await b.eval(`document.querySelector('#installation-code').focus(); 1`);
        await b.type(process.env.SFE_SETUP_CODE ?? 'doc-screenshots-setup');
        await b.clickTitle('Check the setup code');
        await b.waitFor('sfe-installation-form .folder-picker li');
        await sleep(1500);
        await mask(b);
        await b.shot(OUT + 'admin-system-installation.png');
        await b.close();
    },
    async startup() {
        const b = await session({ height: 900 });
        await b.open(admin('system', 'startup'), 2000);
        // Both settings are the whole server's: shown on its tab.
        await b.eval(`document.querySelector('#settings-level-server').click(); 1`);
        await sleep(1200);
        await b.shot(OUT + 'admin-system-startup.png');
        await b.close();
    },
    /** System › E-mail: a provider's SMTP server typed in (no password: "Not set"), then mail turned off again. */
    async mail() {
        const b = await session({ height: 1350 });
        const smtp = {
            'mail.transport': 'smtp',
            'mail.host': 'smtp.example.com',
            'mail.port': 587,
            'mail.userName': 'sfe@example.com',
            'mail.fromAddress': 'sfe@example.com',
        };
        await b.eval(api('PATCH', 'api/v1/settings?level=server', { values: smtp }));
        await b.open(admin('system', 'mail'), 2000);
        await b.eval(`document.querySelector('#settings-level-server')?.click(); 1`);
        await sleep(1500);
        await b.shot(OUT + 'admin-system-mail.png');
        await b.eval(api('PATCH', 'api/v1/settings?level=server', { values: { 'mail.transport': 'none' } }));
        await b.close();
    },
    /**
     * System › Single sign-on: a provider typed in (never reached: the status says why nobody can sign in yet, since
     * the scratch server is in Local mode), the address to register, then the settings emptied again.
     */
    async 'single-sign-on'() {
        const b = await session({ height: 1500 });
        const provider = {
            'singleSignOn.enabled': true,
            'singleSignOn.name': 'Authentik',
            'singleSignOn.issuer': 'https://auth.example.com/application/o/sfe/',
            'singleSignOn.clientId': 'sfe',
            'singleSignOn.createAccounts': true,
            'singleSignOn.groupsClaim': 'groups',
            publicAddress: 'https://files.example.com/',
        };
        await b.eval(api('PATCH', 'api/v1/settings?level=server', { values: provider }));
        await b.open(admin('system', 'single-sign-on'), 2000);
        await b.eval(`document.querySelector('#settings-level-server')?.click(); 1`);
        await sleep(1500);
        await b.shot(OUT + 'admin-system-single-sign-on.png');
        const off = {
            'singleSignOn.enabled': false,
            'singleSignOn.name': '',
            'singleSignOn.issuer': null,
            'singleSignOn.clientId': null,
            'singleSignOn.createAccounts': false,
            'singleSignOn.groupsClaim': null,
            publicAddress: null,
        };
        await b.eval(api('PATCH', 'api/v1/settings?level=server', { values: off }));
        await b.close();
    },
    /**
     * System › Proxy sign-in: Authelia's headers typed in (the scratch server is in Local mode and names no trusted
     * proxy: the status says why nobody signs in that way, and that this page's request came from no trusted proxy),
     * then the settings emptied again.
     */
    async 'proxy-sign-in'() {
        const b = await session({ height: 1400 });
        const authelia = {
            'proxySignIn.enabled': true,
            'proxySignIn.emailHeader': 'Remote-Email',
            'proxySignIn.nameHeader': 'Remote-Name',
            'proxySignIn.groupsHeader': 'Remote-Groups',
            'proxySignIn.signOutAddress': 'https://auth.example.com/logout',
        };
        await b.eval(api('PATCH', 'api/v1/settings?level=server', { values: authelia }));
        await b.open(admin('system', 'proxy-sign-in'), 2000);
        await b.eval(`document.querySelector('#settings-level-server')?.click(); 1`);
        await sleep(1500);
        await b.shot(OUT + 'admin-system-proxy-sign-in.png');
        const off = {
            'proxySignIn.enabled': false,
            'proxySignIn.emailHeader': null,
            'proxySignIn.nameHeader': null,
            'proxySignIn.groupsHeader': null,
            'proxySignIn.signOutAddress': null,
        };
        await b.eval(api('PATCH', 'api/v1/settings?level=server', { values: off }));
        await b.close();
    },
    /**
     * Access tokens of the administrator (the server is in Local mode: only administrators sign in), two used with a
     * Bearer request, one revoked; the dialog showing a new token's secret (made by this scratch server), My account ›
     * Access tokens and the administration's list of every account's tokens. Run on a fresh seed: a rerun on the
     * same database (--shots-only) lists them twice.
     */
    /**
     * My account › E-mail: the administrator (the server is in Local mode: only administrators sign in) asks for a
     * code to a new address, the page waiting for it. Mail is turned on for the shot (an SMTP server never reached:
     * the code goes nowhere), then off again. A rerun within a minute is refused a new code (the shot is the same).
     */
    async 'own-email'() {
        const b = await session({ height: 760 });
        const smtp = { 'mail.transport': 'smtp', 'mail.host': 'smtp.example.com', 'mail.fromAddress': 'sfe@example.com' };
        await b.eval(api('PATCH', 'api/v1/settings?level=server', { values: smtp }));
        await b.eval(api('POST', 'api/v1/me/email', { email: 'admin@example.org', password: 'admin-password-1' }));
        await b.open(admin('account', 'email'), 2000);
        await b.shot(OUT + 'admin-account-email.png');
        await b.eval(api('PATCH', 'api/v1/settings?level=server', { values: { 'mail.transport': 'none' } }));
        await b.close();
    },
    /** My account › Second step at sign-in: the second step being turned on (its QR code and key), then left off. */
    async 'second-step'() {
        const b = await session({ height: 1100 });
        await b.open(admin('account', 'second-step'), 2500);
        await b.eval(`[...document.querySelectorAll('sfe-second-step button')].find(b => b.textContent.includes('Turn on')).click()`);
        await sleep(1500);
        await b.eval(`document.querySelector('sfe-second-step').scrollIntoView({ block: 'start' })`);
        await sleep(300);
        await b.shot(OUT + 'admin-account-second-step.png');
        await b.close();
    },
    /**
     * My account › Passkeys: one passkey added through Chromium's virtual authenticator (CDP `WebAuthn`; the page is
     * at localhost on the server's own computer, where passkeys work without a public address), then the list.
     */
    async passkeys() {
        const b = await session({ height: 900 });
        await b.send('WebAuthn.enable');
        await b.send('WebAuthn.addVirtualAuthenticator', {
            options: {
                protocol: 'ctap2', transport: 'internal', hasResidentKey: true, hasUserVerification: true,
                isUserVerified: true, automaticPresenceSimulation: true,
            },
        });
        await b.open(admin('account', 'passkeys'), 2500);
        // Focused by script: a click by script doesn't move the focus that typing goes to.
        await b.eval(`document.querySelector('#passkey-name').focus(); 1`);
        await b.type('Laptop');
        await b.eval(`document.querySelector('#passkey-password').focus(); 1`);
        await b.type('admin-password-1');
        await b.clickTitle('Make a passkey');
        await sleep(2500);
        await b.shot(OUT + 'admin-account-passkeys.png');
        // Removed after: with a passkey, every sign-in asks for it as a second step, and the next scenes sign in with
        // the password only (they would all fail).
        const removed = await b.eval(`fetch('api/v1/me/passkeys', { headers: { 'X-SFE-Request': '1' } })
            .then(r => r.json())
            .then(own => Promise.all(own.passkeys.map(key => fetch('api/v1/me/passkeys/' + key.id, {
                method: 'DELETE',
                headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' },
                body: JSON.stringify({ password: 'admin-password-1' }),
            }).then(r => r.status))))`);
        if (!removed.length || removed.some(status => status >= 300))
            throw new Error(`the passkey wasn't removed (${JSON.stringify(removed)}): the next scenes can't sign in`);
        await b.close();
    },
    /** My account › Share links: three links given to the external player, one of them revoked. */
    async 'share-links'() {
        const link = path => `fetch('api/v1/files/links', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: JSON.stringify({ path: ${JSON.stringify(path)} }) }).then(r => r.status)`;
        const b = await session({ height: 700 });
        await b.goto(BASE, 1500);
        for (const path of ['Videos/Holidays/Beach walk.webm', 'Videos/Holidays/Campfire.webm', 'Videos/Holidays/Mountain drive.webm'])
            console.log(`link: ${await b.eval(link(path))}`);
        await b.open(admin('account', 'links'), 2500);
        await b.shot(OUT + 'admin-account-links.png');
        await b.close();
    },
    async tokens() {
        const json = (method, url, data) => `fetch('${url}', { method: '${method}', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: JSON.stringify(${JSON.stringify(data)}) }).then(r => r.json())`;
        const use = secret => `fetch('api/v1/browse?path=Photos&limit=1', { credentials: 'omit', headers: { Authorization: 'Bearer ' + ${JSON.stringify(secret)} } }).then(r => r.status)`;
        const days = n => new Date(Date.now() + n * 86_400_000).toISOString();
        const b = await session({ height: 900 });
        await b.goto(BASE, 1500);
        const frame = await b.eval(json('POST', 'api/v1/me/tokens', { name: 'Photo frame', expires: days(90), rights: ['library.browse', 'files.view'] }));
        const backup = await b.eval(json('POST', 'api/v1/me/tokens', { name: 'Nightly backup', expires: days(365) }));
        const old = await b.eval(json('POST', 'api/v1/me/tokens', { name: 'Old sync script', expires: days(30) }));
        for (const token of [frame, backup])
            console.log(`token used: ${await b.eval(use(token.secret))}`);
        await b.eval(api('DELETE', `api/v1/me/tokens/${old.token.id}`));
        // A new one made in the dialog: its secret, shown once.
        await b.open(admin('account', 'tokens'), 3000);
        await b.clickTitle('Make a token for a program');
        await b.realClick('#token-name');
        await b.type('Music player');
        await sleep(300);
        await b.clickTitle('Make the token');
        await b.waitFor('#token-secret');
        await sleep(800);
        await b.shot(OUT + 'token-secret.png');
        await b.clickTitle("Close: the token isn't shown again");
        await sleep(1200);
        await b.shot(OUT + 'admin-account-tokens.png');
        await b.open(admin('access', 'tokens'), 3000);
        await b.shot(OUT + 'admin-access-tokens.png');
        await b.close();
    },
    /**
     * The network drive (WebDAV): File management › Settings at its group, once turned on in the space, then a token
     * made for a drive that reads and changes files, its sheet showing the address and the user name. After the
     * tokens scene (the new token would show in its lists); the drive is turned off again.
     */
    async 'network-drive'() {
        const b = await session({ height: 900 });
        await b.goto(BASE, 1500);
        await b.eval(api('PATCH', 'api/v1/settings?level=tenant', { values: { 'webDav.enabled': true } }));
        await b.open(admin('files', 'settings'), 3000);
        await b.eval(`[...document.querySelectorAll('.settings-group h3')].find(h => h.textContent.trim() === 'Network drive')
            .closest('.settings-group').scrollIntoView({ block: 'center' }); 1`);
        await sleep(500);
        await b.shot(OUT + 'admin-files-network-drive.png');
        await b.open(admin('account', 'tokens'), 3000);
        await b.clickTitle('Make a token for a program');
        await b.realClick('#token-name');
        await b.type('Phone');
        await b.eval(`(() => {
            const use = document.querySelector('#token-use');
            use.value = 'driveWrite';
            use.dispatchEvent(new Event('change'));
            return 1;
        })()`);
        await sleep(300);
        await b.clickTitle('Make the token');
        await b.waitFor('#token-secret');
        await sleep(800);
        await b.shot(OUT + 'token-network-drive.png');
        await b.clickTitle("Close: the token isn't shown again");
        await b.eval(api('PATCH', 'api/v1/settings?level=tenant', { values: { 'webDav.enabled': false } }));
        await b.close();
    },
    /**
     * Background tasks › Sync jobs: a copy job run once and scheduled every day, a mirror tried by a dry run, the
     * schedule form under the mirror, then the sheet changing the mirror with its target's picker open. Run on a
     * fresh seed: a rerun lists the jobs twice.
     */
    async sync() {
        const json = (method, url, data) => `fetch('${url}', { method: '${method}', headers: { 'Content-Type': 'application/json', 'X-SFE-Request': '1' }, body: JSON.stringify(${JSON.stringify(data)}) }).then(r => r.json())`;
        const job = (name, source, target, mode, more = {}) => ({ name, source: { connection: null, path: source }, target: { connection: null, path: target }, mode, exclusions: [], ...more });
        const ended = id => `(async () => { for (let i = 0; i < 60; i++) { const j = await fetch('api/v1/sync-jobs/${id}').then(r => r.json()); if (!j.run) return 1; await new Promise(r => setTimeout(r, 500)); } return 0; })()`;
        const b = await session({ height: 900 });
        await b.goto(BASE, 1500);
        await b.eval(api('POST', 'api/v1/files/folders', { path: '', name: 'Backup' }));
        const copy = await b.eval(json('POST', 'api/v1/sync-jobs', job('Music to the backup', 'Music', 'Backup/Music', 'copy')));
        const mirror = await b.eval(json('POST', 'api/v1/sync-jobs', job('Photos mirror', 'Photos', 'Backup/Photos', 'mirror', { exclusions: ['*.tmp'], deleteLimitCount: 500 })));
        await b.eval(api('POST', 'api/v1/files/folders', { path: 'Backup', name: 'Music' }));
        await b.eval(api('POST', 'api/v1/files/folders', { path: 'Backup', name: 'Photos' }));
        await b.eval(api('POST', `api/v1/sync-jobs/${copy.id}/run`));
        await b.eval(ended(copy.id));
        await b.eval(api('POST', `api/v1/sync-jobs/${mirror.id}/run?dryRun=true`));
        await b.eval(ended(mirror.id));
        const at3 = new Date();
        at3.setHours(3, 0, 0, 0);
        const daily = { task: 'sync', path: null, kind: 'weekly', start: at3.toISOString(), intervalMinutes: 0, days: 127, enabled: true, jobId: copy.id };
        await b.eval(json('POST', 'api/v1/tasks/schedules', daily));
        await b.open(admin('tasks', 'sync'), 3000);
        await b.shot(OUT + 'admin-sync-jobs.png');
        await b.eval(`[...document.querySelectorAll('[data-job="${mirror.id}"] button')].find(x => x.textContent.trim() === 'Schedule').click(); 1`);
        await sleep(1500);
        await b.shot(OUT + 'sync-job-schedule.png');
        await b.eval(`document.querySelector('sfe-schedule-form [title="Close the form without saving"]').click(); 1`);
        await sleep(500);
        await b.eval(`[...document.querySelectorAll('[data-job="${mirror.id}"] button')].find(x => x.textContent.trim() === 'Change').click(); 1`);
        await sleep(1500);
        await b.eval(`[...document.querySelectorAll('[data-side="target"] button')].find(x => x.textContent.trim() === 'Change…').click(); 1`);
        await sleep(1500);
        await b.shot(OUT + 'sync-job-editor.png');
        await b.close();
    },
    /**
     * Background tasks › Webhooks: two webhooks made through the API (one turned off), a third made in the sheet so
     * that its secret shows once, and the sheet itself. The server's calls out go nowhere useful here (Local mode, no
     * receiver): the shots show no messages.
     */
    async webhooks() {
        const hook = (name, url, events, enabled) => ({ name, url, events, enabled });
        const b = await session({ height: 900 });
        await b.goto(BASE, 1500);
        // Those of an earlier run (--shots-only) removed first.
        await b.eval(`fetch('api/v1/webhooks').then(r => r.json()).then(list => Promise.all(list.webhooks.map(w => fetch('api/v1/webhooks/' + w.id, { method: 'DELETE', headers: { 'X-SFE-Request': '1' } })))).then(() => 1)`);
        await b.eval(api('POST', 'api/v1/webhooks', hook('Home Assistant', 'https://example.com/api/webhook/sfe-files', ['files.added', 'scan.ended'], true)));
        await b.eval(api('POST', 'api/v1/webhooks', hook('n8n', 'https://example.com/webhook/sfe', ['task.failed', 'sync.ended'], false)));
        await b.open(admin('tasks', 'webhooks'), 2500);
        await b.clickTitle('Add an address that SFE calls when things happen in this space');
        await sleep(800);
        await b.eval(`(() => {
            const set = (id, value) => { const input = document.querySelector(id); input.value = value; input.dispatchEvent(new Event('input')); };
            set('#webhook-name', 'ntfy');
            set('#webhook-url', 'https://example.com/sfe?tpl=yes');
            document.querySelector('[data-event="scan.ended"] input').click();
            document.querySelector('[data-event="sync.ended"] input').click();
            return 1;
        })()`);
        await sleep(500);
        await b.shot(OUT + 'webhook-editor.png');
        await b.clickTitle('Save the webhook');
        await b.waitFor('#webhook-secret');
        await sleep(800);
        await b.shot(OUT + 'admin-webhooks.png');
        await b.close();
    },
    /**
     * "Open on your phone" on the overview. The app runs in Local mode on localhost, where the card shows no code: the
     * browser's answers say External mode and two addresses on a home network instead (CDP's Fetch domain).
     */
    async phoneInstall() {
        // Tall enough for the whole overview's top: the card is below Getting started and the exposure check.
        const b = await session({ height: 1600 });
        await b.send('Fetch.enable', {
            patterns: [
                { urlPattern: '*api/v1/config*', requestStage: 'Response' },
                { urlPattern: '*api/v1/system/addresses*', requestStage: 'Request' },
            ],
        });
        const reply = (requestId, body) =>
            b.send('Fetch.fulfillRequest', {
                requestId,
                responseCode: 200,
                responseHeaders: [{ name: 'Content-Type', value: 'application/json' }],
                body: Buffer.from(JSON.stringify(body)).toString('base64'),
            });
        b.on('Fetch.requestPaused', async ({ requestId, request }) => {
            if (request.url.includes('system/addresses')) {
                const addresses = ['http://192.168.1.20:5093', 'http://10.0.0.5:5093'];
                return reply(requestId, { addresses, thisComputerOnly: false });
            }
            const { body, base64Encoded } = await b.send('Fetch.getResponseBody', { requestId });
            const config = JSON.parse(base64Encoded ? Buffer.from(body, 'base64').toString() : body);
            await reply(requestId, { ...config, mode: 'external' });
        });
        await b.open('admin', 3000);
        await sleep(1500);
        const card = await b.rect('.phone-card');
        await b.shot(OUT + 'admin-phone-code.png', { x: card.x - 8, y: card.y - 8, width: card.width + 16, height: card.height + 16 });
        await b.close();
    },
    /**
     * The exposure check on a Local server, which only shows when a reverse proxy without forwarding headers brings it
     * the internet: a request from this computer naming a public page is that proxy. Kept for the rest of the run (in
     * memory), so this scene comes after every other one showing the administration overview.
     */
    async exposure() {
        await fetch(BASE + 'api/v1/session', { headers: { Referer: 'https://files.example.org/' } });
        const b = await session({ height: 900 });
        await b.open('admin', 3000);
        const card = await b.rect('.exposure-check');
        await b.shot(OUT + 'admin-exposure-check.png', { x: card.x - 8, y: card.y - 8, width: card.width + 16, height: card.height + 16 });
        await b.close();
    },
    async streams() {
        const b = await session({ height: 900 });
        await b.open(admin('playback', 'streams'), 2000);
        // Two conversions started from this page (leaving it would end them). The sample clips convert in a moment:
        // a slow download makes ffmpeg wait, so that they stay listed until the next refresh shows them.
        await b.send('Network.enable');
        await b.send('Network.emulateNetworkConditions', { offline: false, latency: 0, downloadThroughput: 4000, uploadThroughput: -1 });
        await b.eval(`window.held = [['Videos/Holidays/Beach walk.webm', 0], ['Videos/Timelapses/Clouds.webm', 2]].map(([path, t], i) =>
            fetch('api/v1/streaming/play?' + new URLSearchParams({ path, t: String(t), id: 'doc' + i })).then(r => r.status)); 1`);
        await b.eval(`new Promise(resolve => setTimeout(() => resolve(1), 4500))`);
        await b.shot(OUT + 'admin-playback-streams.png');
        await b.close();
    },
    /**
     * Pairs shown as one tile (picture-stacks.md), in a folder made for the shots and removed after: a RAW + JPEG
     * pair and a Live Photo, their pictures taken from the library (the RAW file and the video from the format
     * samples); then the viewer's buttons for the files of a stack.
     */
    async stacks() {
        const folder = path.join(process.env.SFE_LIBRARY, 'Photos', 'Phone');
        const formats = fileURLToPath(new URL('../../../tests/samples/formats/', import.meta.url));
        fs.mkdirSync(folder, { recursive: true });
        const files = [
            ['IMG_0001.JPG', path.join(process.env.SFE_LIBRARY, 'Photos', 'Sunrise.jpg')],
            ['IMG_0001.DNG', path.join(formats, 'IMG_0001.DNG')],
            ['IMG_0002.JPG', path.join(process.env.SFE_LIBRARY, 'Photos', '2025 Mountains', 'Blue hour.jpg')],
            ['IMG_0002.MOV', path.join(formats, 'IMG_0002.MOV')],
            ['IMG_0003.JPG', path.join(process.env.SFE_LIBRARY, 'Photos', '2025 Mountains', 'Summit.jpg')],
        ];
        for (const [name, from] of files) fs.copyFileSync(from, path.join(folder, name));
        const b = await session({ height: 520 });
        try {
            await b.open('?path=Photos%2FPhone', 4000);
            await b.shot(OUT + 'picture-stacks.png');
            await b.click('a.item-link[href*="IMG_0001.JPG"]');
            await sleep(2500);
            await b.click('.stack-part:nth-child(2)');
            await sleep(2000);
            await b.shot(OUT + 'viewer-stack.png', { x: 0, y: 0, width: 1280, height: 120 });
        } finally {
            await b.close();
            fs.rmSync(folder, { recursive: true, force: true });
        }
    },
    /**
     * Office documents (office-previews.md), in a folder made for the shots and removed after: the samples of
     * make-office.mjs around a picture of a page drawn in the browser (their thumbnail), listed, then the Word
     * document and the spreadsheet in the viewer.
     */
    async office() {
        const folder = path.join(process.env.SFE_LIBRARY, 'Documents', 'Office');
        const b = await session({ height: 720 });
        try {
            await b.open('?path=Documents');
            const page = async type => Buffer.from((await b.eval(`(() => {
                const c = document.createElement('canvas'); c.width = 240; c.height = 320;
                const g = c.getContext('2d'); g.fillStyle = '#fff'; g.fillRect(0, 0, 240, 320);
                g.fillStyle = '#2d5d8a'; g.fillRect(24, 28, 150, 14);
                g.fillStyle = '#9aa3ad'; for (let y = 64; y < 290; y += 14) g.fillRect(24, y, 150 + ((y * 37) % 42), 5);
                return c.toDataURL('${type}', 0.92);
            })()`)).split(',')[1], 'base64');
            fs.mkdirSync(folder, { recursive: true });
            for (const { name, entries } of officeSamples(await page('image/jpeg'), await page('image/png')))
                writeZip(path.join(folder, name), entries);
            await b.open('?path=Documents%2FOffice', 4000);
            await b.shot(OUT + 'office-thumbnails.png');
            await b.click('a.item-link[href*="report.docx"]');
            await sleep(3500);
            await b.shot(OUT + 'viewer-word.png');
            // The spreadsheet, opened from the listing again (no key pressed: no focus ring in the viewer).
            await b.open('?path=Documents%2FOffice', 3000);
            await b.click('a.item-link[href*="budget.xlsx"]');
            await sleep(3500);
            await b.shot(OUT + 'viewer-spreadsheet.png');
        } finally {
            await b.close();
            fs.rmSync(folder, { recursive: true, force: true });
        }
    },
    /**
     * 3D models (model-viewer.md), in a folder made for the shot and removed after: the samples of make-models.mjs
     * (tests/samples/formats), the crate (a glTF with its buffer and picture beside it) in the viewer.
     */
    async models() {
        const folder = path.join(process.env.SFE_LIBRARY, 'Documents', 'Models');
        const samples = fileURLToPath(new URL('../../../tests/samples/formats/', import.meta.url));
        const b = await session({ height: 720 });
        try {
            fs.mkdirSync(folder, { recursive: true });
            for (const name of ['crate.gltf', 'crate.bin', 'crate.png', 'cube.glb', 'pyramid.stl'])
                fs.copyFileSync(path.join(samples, name), path.join(folder, name));
            await b.open('?path=Documents%2FModels', 4000);
            await b.click('a.item-link[href*="crate.gltf"]');
            await sleep(3500);
            await b.shot(OUT + 'viewer-model.png');
        } finally {
            await b.close();
            fs.rmSync(folder, { recursive: true, force: true });
        }
    },
    /**
     * Design files (design-files.md), in a folder made for the shot and removed after: photos of the library drawn in
     * the browser, saved as a Photoshop document (its composite), an Illustrator file and an EPS file (their saved
     * thumbnail), listed.
     */
    async design() {
        const folder = path.join(process.env.SFE_LIBRARY, 'Documents', 'Design');
        const b = await session({ height: 520 });
        try {
            await b.open('?path=Documents');
            // A photo of the library at 480×320: its RGB pixels and its JPEG, both as base64.
            const drawn = async photo => JSON.parse(await b.eval(`(async () => {
                const jpeg = Uint8Array.from(atob('${fs.readFileSync(path.join(process.env.SFE_LIBRARY, photo)).toString('base64')}'), c => c.charCodeAt(0));
                const blob = new Blob([jpeg], { type: 'image/jpeg' });
                const c = document.createElement('canvas'); c.width = 480; c.height = 320;
                const g = c.getContext('2d'); g.drawImage(await createImageBitmap(blob), 0, 0, 480, 320);
                const rgba = g.getImageData(0, 0, 480, 320).data, rgb = new Uint8Array(480 * 320 * 3);
                for (let i = 0, j = 0; i < rgba.length; i += 4) { rgb[j++] = rgba[i]; rgb[j++] = rgba[i + 1]; rgb[j++] = rgba[i + 2]; }
                let binary = ''; for (const byte of rgb) binary += String.fromCharCode(byte);
                return JSON.stringify({ rgb: btoa(binary), jpeg: c.toDataURL('image/jpeg', 0.9).split(',')[1] });
            })()`));
            const summit = await drawn('Photos/2025 Mountains/Summit.jpg');
            const lake = await drawn('Photos/Sunrise.jpg');
            const sky = await drawn('Photos/2025 Mountains/Blue hour.jpg');
            const pixels = Buffer.from(summit.rgb, 'base64');
            fs.mkdirSync(folder, { recursive: true });
            fs.writeFileSync(path.join(folder, 'Summit poster.psd'),
                rgbPhotoshop(480, 320, (x, y) => [...pixels.subarray((y * 480 + x) * 3, (y * 480 + x) * 3 + 3)]));
            fs.writeFileSync(path.join(folder, 'Lake flyer.ai'), illustratorWithThumbnail(Buffer.from(lake.jpeg, 'base64')));
            fs.writeFileSync(path.join(folder, 'Night sky.eps'), epsWithThumbnail(Buffer.from(sky.jpeg, 'base64')));
            await b.open('?path=Documents%2FDesign', 4000);
            await b.shot(OUT + 'design-files.png');
        } finally {
            await b.close();
            fs.rmSync(folder, { recursive: true, force: true });
        }
    },
    /**
     * A comic book (comic-reader.md), in a folder made for the shot and removed after: pages drawn in the browser from
     * photos of the library (panels with captions), saved as a CBZ, read two pages side by side in the viewer.
     */
    async comics() {
        const folder = path.join(process.env.SFE_LIBRARY, 'Documents', 'Comics');
        const b = await session({ height: 760 });
        try {
            await b.open('?path=Documents');
            const photos = ['2025 Mountains/Summit.jpg', '2025 Mountains/Forest trail.jpg', '2025 Mountains/Valley at noon.jpg',
                '2025 Mountains/Starry sky.jpg', '2024 Beach trip/Lighthouse.jpg']
                .map(name => fs.readFileSync(path.join(process.env.SFE_LIBRARY, 'Photos', name)).toString('base64'));
            const pages = JSON.parse(await b.eval(`(async () => {
                const photos = await Promise.all(${JSON.stringify(photos)}.map(data => createImageBitmap(new Blob(
                    [Uint8Array.from(atob(data), c => c.charCodeAt(0))], { type: 'image/jpeg' }))));
                const captions = ['The climb starts at dawn.', 'Into the forest…', 'A lake on the way!', 'Night at the hut.',
                    'The light keeper waves.', 'Home again.'];
                const panel = (g, photo, x, y, w, h, caption) => {
                    const scale = Math.max(w / photo.width, h / photo.height);
                    g.save(); g.beginPath(); g.rect(x, y, w, h); g.clip();
                    g.drawImage(photo, x + (w - photo.width * scale) / 2, y + (h - photo.height * scale) / 2, photo.width * scale, photo.height * scale);
                    g.restore(); g.lineWidth = 6; g.strokeStyle = '#111'; g.strokeRect(x, y, w, h);
                    g.font = 'bold 26px sans-serif'; const width = g.measureText(caption).width + 28;
                    g.fillStyle = '#fff8dc'; g.fillRect(x + 14, y + 14, width, 44); g.strokeRect(x + 14, y + 14, width, 44);
                    g.fillStyle = '#111'; g.fillText(caption, x + 28, y + 45);
                };
                const pages = [];
                for (let n = 0; n < 6; n++) {
                    const c = document.createElement('canvas'); c.width = 600; c.height = 900;
                    const g = c.getContext('2d'); g.fillStyle = '#fff'; g.fillRect(0, 0, 600, 900);
                    if (n === 0) {
                        panel(g, photos[0], 24, 24, 552, 852, 'Hut adventures');
                    } else {
                        panel(g, photos[n % 5], 24, 24, 552, 410, captions[(2 * n - 2) % 6]);
                        panel(g, photos[(n + 2) % 5], 24, 458, 552, 418, captions[(2 * n - 1) % 6]);
                    }
                    pages.push(c.toDataURL('image/jpeg', 0.85).split(',')[1]);
                }
                return JSON.stringify(pages);
            })()`));
            writeZip(path.join(folder, 'Hut adventures.cbz'),
                pages.map((data, n) => ({ name: `Page ${n + 1}.jpg`, data: Buffer.from(data, 'base64') })));
            await b.eval(`localStorage.setItem('sfe.comic.mode', 'double'); localStorage.setItem('sfe.comic.fit', 'height'); 1`);
            await b.open('?path=Documents%2FComics', 4000);
            await b.click('a.item-link[href*="adventures.cbz"]');
            await sleep(3000);
            // The button rather than a key: a key would light the focus ring of the pages.
            await b.eval("document.querySelector('sfe-comic-view [data-turn-right]').click(); 1");
            await sleep(2000);
            await b.shot(OUT + 'viewer-comic.png');
        } finally {
            await b.close();
            fs.rmSync(folder, { recursive: true, force: true });
        }
    },
};

const names = process.argv.slice(2);
for (const name of names.length ? names : Object.keys(scenes)) {
    console.log('--', name);
    try { await scenes[name](); } catch (e) { console.error(name, 'failed:', e.message); }
}
// A scene that failed leaves its browser open, which would keep this script running.
await closeAll();
