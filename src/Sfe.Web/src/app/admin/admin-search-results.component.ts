import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AdminSearchResult, markWords, resultParams } from './admin-search';

/**
 * The results of the administration page's search box, as links with the words searched for marked. Placed on the list
 * itself (`ul[sfeAdminSearchResults]`), which keeps its own attributes in the page's template.
 */
@Component({
    selector: 'ul[sfeAdminSearchResults]',
    imports: [NgTemplateOutlet, RouterLink],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './admin-search-results.component.html',
})
export class AdminSearchResultsComponent {
    readonly results = input.required<AdminSearchResult[]>();
    /** The words searched for, normalized (searchWords). */
    readonly words = input.required<string[]>();
    /** The history state of the links. */
    readonly linkState = input.required<Record<string, boolean>>();
    /** Phones open a result as a new history entry; computers replace the current one (wizards always add one). */
    readonly phone = input.required<boolean>();
    /** A result was opened. */
    readonly found = output<AdminSearchResult>();

    protected readonly resultParams = resultParams;

    protected titleOf(result: AdminSearchResult): string {
        const where = result.where;
        return result.setting ? $localize`Open ${where}:place: at this setting` : $localize`Open ${where}:place:`;
    }

    protected marked(text: string): { text: string; match: boolean }[] {
        return markWords(text, this.words());
    }
}
