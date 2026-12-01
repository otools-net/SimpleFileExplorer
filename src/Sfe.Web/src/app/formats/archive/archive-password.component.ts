import { ChangeDetectionStrategy, Component, ElementRef, input, model, output, viewChild } from '@angular/core';
import { IconComponent } from '../../shared/icon.component';
import { ArchiveListing } from '../format.models';
import { archiveTexts } from './archive-texts';

/**
 * The password form of an archive's view: why it is asked, the password box, Show, Open and Not now, and what went
 * wrong. Placed on the form itself (`form[sfeArchivePassword]`), which keeps its own attributes in the view's
 * template; the view tries the password (`unlock`).
 */
@Component({
    selector: 'form[sfeArchivePassword]',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { '(submit)': 'submit($event)' },
    templateUrl: './archive-password.component.html',
})
export class ArchivePasswordComponent {
    /** The folder shown: whether its list needs the password, and the archive's format. */
    readonly listing = input.required<ArchiveListing>();
    /** A password is being tried. */
    readonly unlocking = input(false);
    /** Why the last password didn't open the archive; null before. */
    readonly problem = input<string | null>(null);
    /** The password shows as typed (kept by the view while the form comes and goes). */
    readonly showPassword = model(false);
    /** Open was asked for with this password. */
    readonly unlock = output<string>();
    /** Not now: browsing on without the password. */
    readonly later = output<void>();

    private readonly passwordBox = viewChild.required<ElementRef<HTMLInputElement>>('passwordBox');
    protected readonly texts = archiveTexts;

    protected submit(event: Event): void {
        this.unlock.emit(this.passwordBox().nativeElement.value);
        event.preventDefault();
    }
}
