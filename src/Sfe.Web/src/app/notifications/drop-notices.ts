import { inject, Injectable } from '@angular/core';
import { ApiRequests } from '../core/api/api-requests';
import { ConfigService } from '../core/config.service';
import { icu } from '../core/i18n/icu';
import { baseName } from '../core/paths';
import { Rights } from '../core/rights';
import { ToastService } from '../core/feedback/toast.service';
import { folderLink } from '../library/library-route';

/** Files that arrived through one of the account's links since it was last told (`POST me/shares/received`). */
export interface DropNews {
    id: number;
    label: string | null;
    /** The link's folder, from the library's top. */
    path: string;
    files: number;
    lastDropped: string | null;
}

/**
 * The files that guests sent through the account's links that receive files (agents/docs/features/file-drop.md), as
 * notifications: one per link for all the files that arrived since the account was last told, with a link to the
 * folder. Asked when the library opens and when the change feed says files arrived (`received`). The server gives
 * each file to one asker only, so two tabs never both tell it.
 */
@Injectable({ providedIn: 'root' })
export class DropNotices extends ApiRequests {
    private readonly config = inject(ConfigService);
    private readonly toasts = inject(ToastService);
    private asking: Promise<void> | null = null;

    /** Takes the news and shows it; nothing when the session can't make links. One ask at a time. */
    check(): Promise<void> {
        if (!this.config.can(Rights.share)) return Promise.resolve();
        this.asking ??= this.take().finally(() => (this.asking = null));
        return this.asking;
    }

    private async take(): Promise<void> {
        let news: DropNews[];
        try {
            news = await this.post<DropNews[]>('me/shares/received', null, undefined, false);
        } catch {
            // Told next time: the files stay untold on the server.
            return;
        }
        for (const item of news) {
            this.toasts.show(dropMessage(item), {
                level: 'success',
                timeout: 8000,
                actions: [
                    {
                        label: $localize`:open the folder that received files:Open`,
                        title: $localize`Open the folder that received the files`,
                        link: folderLink(item.path),
                    },
                ],
            });
        }
    }
}

/** "3 files arrived through the link “Wedding”.": the link named by its title, else its folder. */
export function dropMessage(item: DropNews): string {
    const link = item.label || baseName(item.path) || item.path;
    return icu(
        $localize`{count, plural, one {# file arrived through the link “{link}”.} other {# files arrived through the \
link “{link}”.}}`,
        { count: item.files, link },
    );
}
