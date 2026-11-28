import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { valueOf } from '../../shared/events';
import { injectWizard } from '../wizard-context';
import { AddConnectionDraft } from './add-connection-draft';

/**
 * A kind not set up yet: the settings of the app registered at the provider (Dropbox's app key), as the server
 * declares them. Saved as server settings by Finish, when the sign-in begins; the Providers page edits them later.
 */
@Component({
    selector: 'sfe-add-connection-app',
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `
        <p class="field-hint" i18n>Register an app for SFE at {{ wizard.draft().kindName }} first; the return address
            to give it is on the Providers page. Its settings are saved for the whole server when you finish.</p>
        @for (field of wizard.draft().appFields; track field.id) {
            <label class="field">
                <span>
                    {{ field.label }}
                    <span class="field-hint">{{ field.hint }}</span>
                </span>
                <input
                    type="text"
                    autocomplete="off"
                    spellcheck="false"
                    [attr.data-app]="field.id"
                    [value]="wizard.draft().app[field.id] ?? ''"
                    (input)="set(field.id, value($event))"
                >
                @if (wizard.errors()['app.' + field.id]; as error) {
                    <span class="field-error">{{ error }}</span>
                }
            </label>
        }
        @if (appError(); as error) {
            <span class="field-error">{{ error }}</span>
        }
    `,
})
export class AddConnectionAppStep {
    protected readonly wizard = injectWizard<AddConnectionDraft>();
    protected readonly value = valueOf;
    /** A refusal of the app as a whole (a kind without one). */
    protected readonly appError = computed(() => this.wizard.errors()['app'] ?? null);

    protected set(id: string, value: string): void {
        this.wizard.change({ app: { ...this.wizard.draft().app, [id]: value } });
    }
}
