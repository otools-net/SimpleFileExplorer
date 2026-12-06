import {
    ChangeDetectionStrategy,
    Component,
    computed,
    effect,
    inject,
    signal,
    untracked,
    viewChild,
} from '@angular/core';
import { Title } from '@angular/platform-browser';
import { ThemeService } from '../core/browser/theme.service';
import { readPreference, writePreference } from '../core/browser/preferences';
import { formatDate } from '../core/format';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { IconComponent } from '../shared/icon.component';
import { libraryItemOf, SharedItem } from './share.models';
import { shareTokenOf } from './share-address';
import { guestFormatOf, SharedFiles } from './share-file-source';
import { ShareDrop } from './share-drop';
import { ShareDropComponent } from './share-drop.component';
import { ShareFolder } from './share-folder';
import { ShareItemsComponent, ShareLayout } from './share-items.component';
import { ShareSession } from './share-session';
import { shareTexts } from './share-texts';
import { ShareViewerComponent } from './share-viewer.component';
import { SharedApi } from './shared-api';
import { WhenSeenDirective } from './when-seen.directive';

/** This browser's layout of shared files (per browser, as the library's). */
const LAYOUT_KEY = 'sfe.share.layout';

/**
 * The page that people without an account see when they open a share link (`share#<token>`;
 * agents/docs/features/public-shares.md, §5): the password when the link has one, then the shared file, folder or
 * items, with their viewer and downloads as the share allows. It talks to the guests' routes only (`SharedApi`):
 * nothing of the app's session, configuration or listing is used, and the root keeps the app's keys and notices off.
 */
@Component({
    selector: 'sfe-share-page',
    imports: [
        EmptyStateComponent,
        IconComponent,
        ShareDropComponent,
        ShareItemsComponent,
        ShareViewerComponent,
        WhenSeenDirective,
    ],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'share-page', '(window:hashchange)': 'reload()' },
    templateUrl: './share-page.component.html',
})
export class SharePageComponent {
    private readonly api = inject(SharedApi);
    private readonly title = inject(Title);

    private readonly viewer = viewChild(ShareViewerComponent);

    protected readonly session = new ShareSession(this.api, shareTokenOf(location.hash));
    protected readonly folder = new ShareFolder(this.api, this.session);
    /** The files sent through a link that receives files. */
    protected readonly drop = new ShareDrop(this.api, this.session);
    protected readonly share = this.session.share;
    protected readonly state = this.session.state;
    protected readonly texts = shareTexts;
    protected readonly password = signal('');
    protected readonly layout = signal<ShareLayout>(readPreference(LAYOUT_KEY) === 'list' ? 'list' : 'grid');

    /** The share allows downloads and has some left. */
    protected readonly canDownload = computed(() => {
        const share = this.share();
        return Boolean(share?.allowDownload) && share?.downloadsLeft !== 0;
    });
    protected readonly files: SharedFiles = {
        api: this.api,
        id: () => this.share()?.id ?? 0,
        canDownload: () => this.canDownload(),
        pass: () => this.session.pass(),
        renewed: (pass) => this.session.renewed(pass),
    };
    /** What the share lists: its one file, or the files of the folder shown. */
    protected readonly listed = computed((): SharedItem[] => {
        const share = this.share();
        if (share?.kind === 'file') return share.file ? [share.file] : [];
        return this.folder.files();
    });
    protected readonly folders = computed(() => (this.share()?.kind === 'file' ? [] : this.folder.folders()));
    protected readonly listedItems = computed(() => this.listed().map(libraryItemOf));
    protected readonly viewable = (item: SharedItem): boolean => guestFormatOf(libraryItemOf(item)) !== null;
    /** The line under the title about downloads: view only, none left, or how many are left. */
    protected readonly downloadNote = computed(() => {
        const share = this.share();
        if (!share || share.kind === 'drop') return null;
        if (!share.allowDownload) return this.texts.viewOnly();
        if (share.downloadsLeft === 0) return this.texts.noDownloadsLeft();
        return share.downloadsLeft === null ? null : this.texts.downloadsLeft(share.downloadsLeft);
    });
    protected readonly expiryNote = computed(() => {
        const expires = this.share()?.expires;
        return expires ? this.texts.expires(formatDate(expires)) : null;
    });
    /** "Download all": the whole share as a zip, or the folder shown. */
    protected readonly zipUrl = computed(() => {
        const share = this.share();
        if (!share || !this.canDownload() || share.kind === 'file' || !this.listed().length) return null;
        return this.api.zip(share.id, this.folder.path());
    });
    protected readonly zipHint = computed(() =>
        this.folder.path() ? this.texts.downloadFolderHint() : this.texts.downloadAllHint(),
    );
    protected readonly empty = computed(
        () => !this.folder.loading() && !this.folder.failed() && !this.folder.items().length,
    );

    constructor() {
        // The theme this browser chose, else the last server default it saw (no configuration is read here).
        inject(ThemeService);
        this.title.setTitle(this.texts.pageTitle());
        effect(() => {
            const name = this.share()?.name;
            if (name) this.title.setTitle(name);
        });
        // Listed once the share opened (not again when its summary is read again).
        const opened = computed(() => (this.state() === 'ready' ? (this.share()?.id ?? null) : null));
        effect(() => {
            if (opened() !== null) untracked(() => void this.showShare());
        });
        void this.session.start();
    }

    protected submitPassword(event: Event): void {
        event.preventDefault();
        const password = this.password();
        if (password) void this.session.submitPassword(password);
    }

    protected typePassword(event: Event): void {
        this.password.set((event.target as HTMLInputElement).value);
    }

    protected setLayout(layout: ShareLayout): void {
        this.layout.set(layout);
        writePreference(LAYOUT_KEY, layout);
    }

    protected openFile(item: SharedItem): void {
        this.viewer()?.open(libraryItemOf(item));
    }

    protected openFolder(item: SharedItem): void {
        void this.folder.openFolder(item);
    }

    protected openCrumb(index: number): void {
        void this.folder.openCrumb(index);
    }

    protected loadMore(): void {
        void this.folder.loadMore();
    }

    /** A download started: the downloads left are read again once the server counted it. */
    protected countDownload(): void {
        if (this.share()?.downloadsLeft !== null) setTimeout(() => void this.session.refresh(), 1500);
    }

    /** Another link pasted in this tab's address: opened from the start. */
    protected reload(): void {
        location.reload();
    }

    protected retry(): void {
        location.reload();
    }

    private async showShare(): Promise<void> {
        const share = this.share();
        // A link that receives files lists nothing.
        if (share?.kind === 'drop') return;
        if (share?.kind !== 'file') {
            await this.folder.openTop();
            return;
        }
        // A share of one file opens it in the viewer at once.
        if (share.file) setTimeout(() => this.openFile(share.file as SharedItem));
    }
}
