import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { redirected } from '../../core/api/api.service';
import { forgetReceived, readReceived } from '../../core/browser/received-inbox';
import { ThemeService } from '../../core/browser/theme.service';
import { ConfigService } from '../../core/config.service';
import { formatSize } from '../../core/format';
import { icu } from '../../core/i18n/icu';
import { baseName } from '../../core/paths';
import { Rights } from '../../core/rights';
import { HomeFolderService } from '../../library/home-folder/home-folder.service';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { IconComponent } from '../../shared/icon.component';
import { folderBrowser, FolderBrowserComponent } from '../folder-browser.component';
import { PickedFile } from '../uploads/upload.models';
import { UploadQueue } from '../uploads/uploads';
import { BrandMarkComponent } from '../../core/branding/brand-mark.component';

/** What the page shows: the files and the folder picker, or why it can't. */
type ReceivedState = 'loading' | 'unreachable' | 'failed' | 'empty' | 'signIn' | 'noRight' | 'ready';

/**
 * `received`: files shared to SFE from another app on a phone (the installed app's share target, Android). The
 * service worker kept them on the device (core/browser/received-inbox.ts); here the person opens the folder they
 * should go to, the home folder first, and they are uploaded there with the person's rights (the resumable uploads of
 * UploadQueue, shown in the listing that opens). Someone without the right to upload is told why, and may discard them.
 */
@Component({
    selector: 'sfe-received-page',
    imports: [RouterLink, IconComponent, EmptyStateComponent, FolderBrowserComponent, BrandMarkComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'dashboard-page received-page' },
    templateUrl: './received-page.component.html',
})
export class ReceivedPageComponent implements OnInit {
    private readonly config = inject(ConfigService);
    private readonly theme = inject(ThemeService);
    private readonly homes = inject(HomeFolderService);
    private readonly uploads = inject(UploadQueue);
    private readonly router = inject(Router);
    private readonly route = inject(ActivatedRoute);
    private readonly title = inject(Title);

    protected readonly state = signal<ReceivedState>('loading');
    protected readonly problem = signal('');
    protected readonly files = signal<PickedFile[]>([]);
    protected readonly browser = folderBrowser();
    protected readonly failedText = $localize`SFE could not keep the shared files on this device, maybe because they \
are too large. Open a folder in SFE and use its Upload button instead.`;
    protected readonly emptyText = $localize`No files are waiting to be uploaded. To send files to SFE, share them \
from another app on your phone and choose SFE.`;

    protected readonly summary = computed(() => {
        const files = this.files();
        const size = formatSize(files.reduce((total, picked) => total + picked.file.size, 0));
        return icu(
            $localize`{count, plural, one {You shared one file with SFE ({size}).} \
other {You shared # files with SFE ({size}).}}`,
            { count: files.length, size },
        );
    });
    /** Why the folder open can't take the files; null when it can. */
    protected readonly refusal = computed(() => {
        if (!this.browser.listing()) return $localize`Open a folder.`;
        return this.browser.allows(Rights.uploadFiles)
            ? null
            : $localize`You can't upload files into this folder. Open another one.`;
    });
    protected readonly targetName = computed(() => baseName(this.browser.target()) || this.config.libraryName());

    async ngOnInit(): Promise<void> {
        this.title.setTitle($localize`Upload shared files – SFE`);
        if (this.route.snapshot.queryParamMap.has('failed')) {
            this.state.set('failed');
            return;
        }
        try {
            const config = this.config.config() ?? (await this.config.load());
            this.theme.setDefault(config.theme);
        } catch (error) {
            // Without a session the sign-in page opens, and comes back here: the files wait.
            if (!redirected(error)) this.unreachable(error);
            return;
        }
        this.files.set(await readReceived().catch(() => []));
        this.state.set(this.firstState());
        if (this.state() === 'ready') await this.openHome();
    }

    /** Uploads the files into the folder open, which the listing then shows with the uploads' progress. */
    protected async upload(): Promise<void> {
        const target = this.browser.target();
        const files = this.files();
        await this.router.navigate(['/'], { queryParams: { path: target || null } });
        void this.uploads.add(files, target, null);
        await forgetReceived();
    }

    /** Forgets the files without uploading them. */
    protected async discard(): Promise<void> {
        await forgetReceived();
        await this.router.navigate(['/']);
    }

    protected sizeOf(picked: PickedFile): string {
        return formatSize(picked.file.size);
    }

    private firstState(): ReceivedState {
        if (!this.files().length) return 'empty';
        if (this.config.can(Rights.uploadFiles)) return 'ready';
        return this.config.user() ? 'noRight' : 'signIn';
    }

    /** The home folder, when the account has one; else the top of the library. */
    private async openHome(): Promise<void> {
        await this.homes.load();
        await this.browser.browse(this.homes.path() ?? '', null);
    }

    private unreachable(error: unknown): void {
        this.problem.set(error instanceof Error ? error.message : String(error));
        this.state.set('unreachable');
    }
}
