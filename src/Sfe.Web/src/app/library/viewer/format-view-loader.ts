import { effect, inject, signal, Type, untracked } from '@angular/core';
import { LazyStyles } from '../../core/browser/lazy-styles';
import { FileFormat } from '../../formats/formats';

/**
 * The component of the format shown, loaded the first time one of its files is shown, with the reader's styles (made
 * by `ViewerComponent`, in its injection context: it runs an effect).
 */
export class FormatViewLoader {
    /** The component of the format shown, once loaded. */
    readonly component = signal<Type<unknown> | null>(null);
    readonly failed = signal(false);

    constructor(format: () => FileFormat | null) {
        const styles = inject(LazyStyles);
        effect(() => {
            const shown = format();
            const view = shown?.view;
            untracked(() => {
                this.failed.set(false);
                if (!view || !('load' in view)) {
                    this.component.set(null);
                    return;
                }
                void Promise.all([view.load(), styles.load('reader')]).then(
                    ([component]) => {
                        if (format() === shown) this.component.set(component);
                    },
                    () => {
                        if (format() === shown) this.failed.set(true);
                    },
                );
            });
        });
    }
}
