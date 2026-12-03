import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, signal, viewChild } from '@angular/core';
import { Api } from '../core/api/api.service';
import { TagDetails } from '../core/models/tag.models';
import { Dialogs } from '../library/dialogs.service';
import { IconComponent } from '../shared/icon.component';
import { TagChipComponent } from './tag-chip.component';
import { libraryFiles } from './tags';

/**
 * All the tags, found by name, shorthand or alias; a click edits one, and new ones are created from here. Shown in
 * the Tags section of the administration page and in the tag manager dialog; `load()` fills it.
 */
@Component({
    selector: 'sfe-tag-list',
    imports: [IconComponent, NgTemplateOutlet, TagChipComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'tag-manager' },
    templateUrl: './tag-list.component.html',
})
export class TagListComponent {
    private readonly api = inject(Api);
    private readonly dialogs = inject(Dialogs);
    private readonly search = viewChild.required<ElementRef<HTMLInputElement>>('search');

    protected readonly results = signal<{ matches: TagDetails[]; descendants: TagDetails[] } | null>(null);
    protected readonly error = signal<string | null>(null);
    private timer = 0;
    private sequence = 0;

    constructor() {
        inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
    }

    focus(): void {
        this.search().nativeElement.focus();
    }

    async load(): Promise<void> {
        const request = ++this.sequence;
        try {
            const results = await this.api.tags({ q: this.search().nativeElement.value.trim(), limit: 1000 });
            if (request !== this.sequence) return;
            this.results.set(results);
            this.error.set(null);
        } catch (error) {
            if (request === this.sequence) this.error.set((error as Error).message);
        }
    }

    protected onInput(): void {
        clearTimeout(this.timer);
        this.timer = setTimeout(() => this.load(), 150);
    }

    protected details(tag: TagDetails): string {
        return [
            tag.shorthand ? $localize`Shorthand: ${tag.shorthand}:shorthand:` : null,
            tag.aliases.length ? $localize`Aliases: ${tag.aliases.join(', ')}:aliases:` : null,
            tag.parents.length
                ? $localize`Parents: ${tag.parents.map((p) => p.displayName).join(', ')}:parents:`
                : null,
            [
                tag.isCategory ? $localize`:a tag grouping others:category` : null,
                tag.isHidden ? $localize`:a tag left out of searches:hidden` : null,
            ]
                .filter(Boolean)
                .join(', ') || null,
        ]
            .filter(Boolean)
            .join(' · ');
    }

    protected editTitle(tag: TagDetails): string {
        return $localize`Edit the tag “${tag.displayName}:tag:”.`;
    }

    protected files(tag: TagDetails): string {
        return libraryFiles(tag.fileCount);
    }

    protected async edit(tag: TagDetails): Promise<void> {
        if (await this.dialogs.tagEditor()?.open(tag.id)) void this.load();
    }

    protected async create(): Promise<void> {
        if (await this.dialogs.tagEditor()?.open(null, { name: this.search().nativeElement.value.trim() }))
            void this.load();
    }
}
