import {
    afterNextRender,
    ChangeDetectionStrategy,
    Component,
    computed,
    effect,
    ElementRef,
    inject,
    Injector,
    input,
    signal,
    untracked,
    viewChild,
} from '@angular/core';
import { ApiError } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { isFileConflict } from '../core/models/models';
import { baseName } from '../core/paths';
import { PlaceFiles } from '../core/place-files';
import { Rights } from '../core/rights';
import { BusyDirective, whileBusy } from '../shared/busy.directive';
import { IconComponent } from '../shared/icon.component';
import { ListingStore } from '../library/listing.store';
import type { FolderBrowser } from './folder-browser.component';

/**
 * New folder in the folder picker of Move to… and Copy to…, as in a desktop's folder dialogs: a button under the
 * folders, then a field for the name of a folder to make in the folder shown. Once made, the picker opens the new
 * folder, so that what is moved or copied goes into it. Offered only where the session may create folders (the
 * library's `files.createFolders` there, a connection written to). The server checks the name, as for New folder….
 */
@Component({
    selector: 'sfe-new-folder-row',
    imports: [BusyDirective, IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './new-folder-row.component.html',
})
export class NewFolderRowComponent {
    private readonly files = inject(PlaceFiles);
    private readonly store = inject(ListingStore);
    private readonly config = inject(ConfigService);
    private readonly injector = inject(Injector);
    readonly browser = input.required<FolderBrowser>();
    private readonly field = viewChild<ElementRef<HTMLInputElement>>('field');
    private readonly startButton = viewChild<ElementRef<HTMLButtonElement>>('startButton');

    protected readonly naming = signal(false);
    protected readonly name = signal('');
    protected readonly busy = signal(false);
    protected readonly error = signal<string | null>(null);
    protected readonly allowed = computed(() => !this.browser().top() && this.browser().allows(Rights.createFolders));
    protected readonly folderName = computed(() => baseName(this.browser().target()) || this.browser().placeName());

    constructor() {
        // A name typed for one folder is not kept when the picker opens another.
        effect(() => {
            this.browser().target();
            this.browser().connection();
            untracked(() => this.forget());
        });
    }

    protected start(): void {
        this.naming.set(true);
        this.name.set($localize`:name given to a new folder:New folder`);
        this.error.set(null);
        afterNextRender(
            () => {
                const field = this.field()?.nativeElement;
                field?.focus();
                field?.select();
            },
            { injector: this.injector },
        );
    }

    /**
     * Closes the field and gives the focus back to New folder: left on the page, the next Esc would also reach the
     * listing (which clears the selection) while it closes the dialog.
     */
    protected cancel(): void {
        this.forget();
        afterNextRender(() => this.startButton()?.nativeElement.focus(), { injector: this.injector });
    }

    private forget(): void {
        this.naming.set(false);
        this.error.set(null);
    }

    protected changed(event: Event): void {
        this.name.set((event.target as HTMLInputElement).value);
        this.error.set(null);
    }

    /** Esc closes the field only, not the dialog around the picker. */
    protected escape(event: Event): void {
        event.preventDefault();
        event.stopPropagation();
        this.cancel();
    }

    protected async submit(event: Event): Promise<void> {
        event.preventDefault();
        const name = this.name();
        if (!name.trim() || this.busy()) return;
        const browser = this.browser();
        const parent = browser.target();
        const connection = browser.connection();
        try {
            const result = await whileBusy(this.busy, () => this.files.createFolder(parent, name, connection));
            if (isFileConflict(result)) {
                this.error.set(result.detail ?? $localize`The folder could not be made.`);
                return;
            }
            if (connection === (this.config.place()?.id ?? null)) this.store.applyAdded(result);
            this.forget();
            await browser.browse(result.path, connection);
        } catch (error) {
            this.error.set(
                error instanceof ApiError && error.status === 404
                    ? $localize`This folder isn't there any more. It may have been moved or deleted.`
                    : (error as Error).message,
            );
        }
    }
}
