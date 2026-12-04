import { ChangeDetectionStrategy, Component, signal, viewChild } from '@angular/core';
import { pageChoice, PhoneChoice } from '../../shared/qr/phone-addresses';
import { PhoneLinkComponent } from '../../shared/qr/phone-link.component';
import { SheetComponent } from '../../shared/sheet.component';
import { registerDialog } from '../dialogs.service';

/**
 * "Open on your phone…" of the ⋮ menu, for everyone: a QR code of the page's own address (the folder, search or file
 * shown), to go on with it on a phone. Client only: it never asks the server for its addresses (the administration
 * overview's card does, for server administrators); a page opened at `localhost` gets the reason instead.
 */
@Component({
    selector: 'sfe-phone-link-dialog',
    imports: [PhoneLinkComponent, SheetComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `
        <sfe-sheet #sheet heading="Open on your phone" i18n-heading variant="phone-link-sheet">
            @if (choice(); as choice) {
                <sfe-phone-link [choice]="choice" />
            }
            <span sheetFooter class="spacer"></span>
            <button sheetFooter type="button" class="button" (click)="sheet.close()" i18n>Close</button>
        </sfe-sheet>
    `,
})
export class PhoneLinkDialog {
    private readonly sheet = viewChild.required<SheetComponent>('sheet');
    protected readonly choice = signal<PhoneChoice | null>(null);

    constructor() {
        registerDialog((dialogs) => dialogs.phoneLink, this);
    }

    /** Opens on the page's address as it is now. */
    open(): void {
        this.choice.set(pageChoice(new URL(location.href)));
        this.sheet().open();
    }
}
