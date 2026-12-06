import {
    ChangeDetectionStrategy,
    Component,
    computed,
    effect,
    inject,
    OnInit,
    signal,
    untracked,
    viewChild,
} from '@angular/core';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute } from '@angular/router';
import { Api, redirected } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { ToastService } from '../core/feedback/toast.service';
import { copyText, CopyPathService } from '../core/copy-path.service';
import { MenuEntry, usePageMenu } from '../menus/context-menu';
import { baseName } from '../core/paths';
import { LibraryItem } from '../core/models/models';
import { IconComponent } from '../shared/icon.component';
import { waitForTrickplay } from '../trickplay/trickplay';
import { enterPlace } from '../library/connection-pages';
import { videoLinkTexts as links } from './player-texts';
import { VideoPlayerComponent } from './video-player.component';

/**
 * `player?path=…&t=…`: one video in the player of the viewer, filling its own window (opened from the viewer, W).
 * `t` is the position to start from (where the viewer left off). Always dark.
 */
@Component({
    selector: 'sfe-player-page',
    imports: [IconComponent, VideoPlayerComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'player-page', '(document:keydown)': 'onKeydown($event)' },
    templateUrl: './player-page.component.html',
})
export class PlayerPageComponent implements OnInit {
    protected readonly config = inject(ConfigService);
    private readonly toasts = inject(ToastService);
    private readonly api = inject(Api);
    private readonly title = inject(Title);

    private readonly player = viewChild(VideoPlayerComponent);

    private readonly params = inject(ActivatedRoute).snapshot.queryParamMap;

    protected readonly path = this.params.get('path') || '';
    protected readonly name = baseName(this.path);
    protected readonly startAt = Math.max(0, Number(this.params.get('t')) || 0);
    /** The video, for the account's playback: reported as it plays (watched-and-resume.md). */
    protected readonly playbackOf: LibraryItem = {
        name: this.name,
        path: this.path,
        kind: 'video',
        extension: null,
        size: null,
        modified: null,
    };
    protected readonly state = signal<'loading' | 'playing' | 'unsupported' | 'no-video' | 'unreachable'>('loading');
    protected readonly error = signal('');
    protected readonly urls = this.config.urls;
    protected readonly links = links;
    /** The server's conversion failed too. */
    protected readonly converted = signal(false);

    /** The server's conversion, once the configuration says it converts videos. */
    protected readonly stream = computed(() => (this.config.config() ? this.config.videoStream(this.path) : null));
    protected readonly poster = computed(() =>
        this.config.config()?.features.thumbnails ? this.config.links.thumbnail(this.path) : null,
    );

    constructor() {
        // A right click anywhere: the player's controls, then the video's links.
        const copyPaths = inject(CopyPathService);
        usePageMenu({
            kind: 'page',
            key: 'player-page',
            name: this.name,
            entries: () => {
                const entries: MenuEntry[] = [...(this.player()?.menuEntries() ?? [])];
                if (this.player())
                    entries.push({
                        id: 'copyTimeLink',
                        label: links.copyTimeLink(),
                        icon: 'clock',
                        title: links.copyTimeLinkHint(),
                        run: () => void this.copyTimeLink(),
                    });
                if (this.urls()?.externalName)
                    entries.push({
                        id: 'external',
                        label: links.external(this.urls()?.externalName),
                        icon: 'play',
                        title: links.externalHint(this.config.links.externalName),
                        run: () => this.openExternal(),
                    });
                if (this.state() !== 'loading' && this.config.can('files.download'))
                    entries.push({
                        id: 'download',
                        label: $localize`Download`,
                        icon: 'download',
                        title: $localize`Save the video to this device.`,
                        href: this.config.links.download(this.path),
                    });
                if (copyPaths.enabled())
                    entries.push({
                        id: 'copyPath',
                        label: $localize`Copy full path`,
                        icon: 'copy',
                        title: $localize`Copy where it is on the server.`,
                        run: () => void copyPaths.copy(this.path),
                    });
                return entries;
            },
        });
        // Scrub previews, waiting for them while the background job has the video queued.
        effect(() => {
            const player = this.player();
            if (!player) return;
            untracked(() => {
                player.focus();
                if (!this.config.value.features.trickplay) return;
                void waitForTrickplay(this.api, this.path, () => this.player() === player).then((trickplay) => {
                    if (trickplay && this.player() === player)
                        player.setTrickplay(trickplay, (index) =>
                            this.config.links.trickplaySheet(this.path, index, trickplay.version),
                        );
                });
            });
        });
    }

    async ngOnInit(): Promise<void> {
        if (!this.name) {
            this.state.set('no-video');
            return;
        }
        this.title.setTitle(`${this.name} – SFE`);
        // A connection's video (`?c=`): its own addresses, no conversion.
        enterPlace(this.config, Number(this.params.get('c')) || null);
        try {
            await this.config.load();
        } catch (error) {
            // Not signed in, or the server is not set up: the sign-in or setup page opens instead.
            if (redirected(error)) return;
            this.error.set((error as Error).message);
            this.state.set('unreachable');
            return;
        }
        this.state.set('playing');
    }

    protected openExternal(): void {
        this.config
            .openExternal(this.path)
            .catch((error: Error) => this.toasts.error($localize`Could not open the video: ${error.message}:reason:`));
    }

    /**
     * Same shortcuts as in the viewer (Space/K, J/L, F, M, S); focused buttons and the seek bar keep their own keys.
     */
    protected onKeydown(event: KeyboardEvent): void {
        const target = event.target as Element;
        if ((event.key === ' ' || event.key === 'Enter') && target.closest?.('button, a')) return;
        if (target.matches?.('input[type="range"]') && event.key.startsWith('Arrow')) return;
        if (this.player()?.handleKey(event)) event.preventDefault();
    }

    /** This page's address, playing from where the video is now. */
    private async copyTimeLink(): Promise<void> {
        try {
            await copyText(
                new URL(
                    this.config.links.player(this.path, Math.floor(this.player()?.currentTime() ?? 0)),
                    document.baseURI,
                ).href,
            );
            this.toasts.show($localize`Link copied.`);
        } catch {
            this.toasts.show($localize`Could not copy the link.`, { level: 'error' });
        }
    }
}
