import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { Api } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';
import { icu } from '../core/i18n/icu';
import { registerDialog } from '../library/dialogs.service';
import { collectionParams } from '../library/library-route';
import { BusyDirective, whileBusy } from '../shared/busy.directive';
import { IconComponent } from '../shared/icon.component';
import { SheetComponent } from '../shared/sheet.component';
import { COLLECTION_NAME_LENGTH, CollectionView } from './collection.models';
import { CollectionState } from './collection-state';

/** What the dialog is open for. */
type Mode =
    | { kind: 'add'; paths: string[] }
    | { kind: 'create' }
    | { kind: 'rename'; collection: CollectionView }
    | { kind: 'delete'; collection: CollectionView };

/**
 * The dialog of collections (collections.md): Add to collection… (pick one of the account's collections, or name a
 * new one), New collection…, Rename… and Delete… of a collection. Shown with the listing's dialogs (deferred).
 */
@Component({
    selector: 'sfe-collection-dialog',
    imports: [BusyDirective, IconComponent, SheetComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './collection.dialog.html',
})
export class CollectionDialog {
    private readonly api = inject(Api);
    private readonly router = inject(Router);
    private readonly toasts = inject(ToastService);
    protected readonly state = inject(CollectionState);
    private readonly sheet = viewChild.required<SheetComponent>('sheet');
    private readonly input = viewChild<ElementRef<HTMLInputElement>>('input');

    protected readonly maxLength = COLLECTION_NAME_LENGTH;
    protected readonly mode = signal<Mode | null>(null);
    protected readonly name = signal('');
    protected readonly busy = signal(false);
    /** The account's own collections, which it may add files to. */
    protected readonly own = computed(() => (this.state.list() ?? []).filter((c) => c.mine));

    protected readonly heading = computed(() => {
        switch (this.mode()?.kind) {
            case 'add':
                return $localize`:dialog title:Add to collection`;
            case 'rename':
                return $localize`:dialog title:Rename the collection`;
            case 'delete':
                return $localize`:dialog title:Delete the collection`;
            default:
                return $localize`:dialog title:New collection`;
        }
    });
    protected readonly subtitle = computed(() => {
        const mode = this.mode();
        if (mode?.kind === 'add')
            return icu($localize`{count, plural, one {# file} other {# files}}`, { count: mode.paths.length });
        return mode?.kind === 'rename' || mode?.kind === 'delete' ? mode.collection.name : null;
    });

    constructor() {
        registerDialog((dialogs) => dialogs.collection, this);
    }

    /** Add to collection… of the files at `paths`. */
    add(paths: string[]): void {
        void this.state.reload();
        this.open({ kind: 'add', paths }, '');
    }

    /** New collection…: an empty one, opened once made. */
    create(): void {
        this.open({ kind: 'create' }, '');
    }

    rename(collection: CollectionView): void {
        this.open({ kind: 'rename', collection }, collection.name);
    }

    /** Asks before deleting `collection` (its files stay). */
    delete(collection: CollectionView): void {
        this.open({ kind: 'delete', collection }, '');
    }

    /** Puts the files into the collection picked. */
    protected pick(collection: CollectionView): void {
        const mode = this.mode();
        if (mode?.kind !== 'add') return;
        void this.attempt(async () => {
            this.added(await this.api.addToCollection(collection.id, mode.paths), mode.paths.length);
        });
    }

    /** The form: a new collection (with the files, when adding), the new name, or the deletion. */
    protected submit(event: Event): void {
        event.preventDefault();
        const mode = this.mode();
        const name = this.name().trim();
        if (mode && (mode.kind === 'delete' || name)) void this.attempt(() => this.run(mode, name));
    }

    /** Runs `task` once at a time, then closes the dialog; says why when it fails, and stays open. */
    private async attempt(task: () => Promise<void>): Promise<void> {
        if (this.busy()) return;
        try {
            await whileBusy(this.busy, task);
            this.sheet().close();
        } catch (error) {
            this.toasts.error($localize`Could not change the collection: ${(error as Error).message}:reason:`);
        }
    }

    private async run(mode: Mode, name: string): Promise<void> {
        switch (mode.kind) {
            case 'add': {
                const view = await this.api.createCollection({ name, paths: mode.paths });
                this.added(view, mode.paths.length);
                return;
            }
            case 'create': {
                const view = await this.api.createCollection({ name });
                this.state.changed(view);
                await this.state.reload();
                void this.router.navigate(['/'], { queryParams: collectionParams(view.id) });
                return;
            }
            case 'rename':
                this.state.changed(await this.api.updateCollection(mode.collection.id, { name }));
                return;
            case 'delete': {
                const listed = this.state.current()?.id === mode.collection.id;
                await this.api.deleteCollection(mode.collection.id);
                this.state.removed(mode.collection.id);
                this.toasts.success($localize`Collection “${mode.collection.name}:name:” deleted.`);
                if (listed) void this.router.navigate(['/']);
                return;
            }
        }
    }

    /** Says what was added, with a button that opens the collection. */
    private added(view: CollectionView, count: number): void {
        this.state.changed(view);
        void this.state.reload();
        this.toasts.success(
            icu($localize`{count, plural, one {Added # file to “{name}”.} other {Added # files to “{name}”.}}`, {
                count,
                name: view.name,
            }),
            {
                action: {
                    label: $localize`:button:Open`,
                    title: $localize`Show the collection “${view.name}:name:”.`,
                    link: this.router.serializeUrl(
                        this.router.createUrlTree(['/'], { queryParams: collectionParams(view.id) }),
                    ),
                },
            },
        );
    }

    private open(mode: Mode, name: string): void {
        this.mode.set(mode);
        this.name.set(name.slice(0, COLLECTION_NAME_LENGTH));
        this.sheet().open();
        setTimeout(() => {
            const input = this.input()?.nativeElement;
            input?.focus();
            input?.select();
        });
    }
}
