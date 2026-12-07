import { ChangeDetectionStrategy, Component, computed, inject, output, viewChild } from '@angular/core';
import { ConfigService } from '../../core/config.service';
import { Rights } from '../../core/rights';
import { SheetComponent } from '../../shared/sheet.component';
import { registerDialog } from '../dialogs.service';

interface SyntaxRow {
    examples: string[];
    meaning: string;
}

interface SyntaxSection {
    title: string;
    rows: SyntaxRow[];
}

/** The query language in short, by theme; docs/reference/search-syntax.md has the fine print. */
export const SEARCH_SYNTAX: SyntaxSection[] = [
    {
        title: $localize`Words`,
        rows: [
            { examples: ['cat dog'], meaning: $localize`Finds names containing both words.` },
            { examples: ['cat, dog'], meaning: $localize`Finds names containing either word.` },
            { examples: ['cat -kitten'], meaning: $localize`Leaves out names containing a word.` },
            {
                examples: ['*holiday'],
                meaning: $localize`Matches the whole path, not just the name; a * at the start counts for the \
whole search.`,
            },
        ],
    },
    {
        title: $localize`File properties`,
        rows: [
            {
                examples: ['s:>1gb', 's:<=10mb', 's:700mb'],
                meaning: $localize`Size: larger than, smaller than or about.`,
            },
            { examples: ['e:mp4'], meaning: $localize`Extension; several find either one.` },
            {
                examples: ['type:image', 'type:video', 'type:audio', 'type:other'],
                meaning: $localize`Kind of file, known by its extension.`,
            },
        ],
    },
    {
        title: $localize`Photos, videos and audio`,
        rows: [
            {
                examples: ['w:>=1920', 'h:<720', 'r:1920x1080'],
                meaning: $localize`Resolution in pixels: the width, the height, or both sides.`,
            },
            { examples: ['r:hr', 'r:lr'], meaning: $localize`High or low resolution, as the HR and LR marks say.` },
            {
                examples: ['d:>10m', 'd:<30s', 'd:1:30'],
                meaning: $localize`Duration of videos and audio: longer than, shorter than or about.`,
            },
            {
                examples: ['taken:2024-07', 'taken:>=2024', 'taken:2024-07-01..2024-07-31'],
                meaning: $localize`The date that the photo or video was taken: a year, a month or a day, from a date \
onwards, or between two dates.`,
            },
            {
                examples: ['camera:"X100V"', 'iso:>3200', 'gps:yes'],
                meaning: $localize`The camera's make or model, the ISO, and whether the file says where it was taken.`,
            },
            {
                examples: ['artist:"Nina Simone"', 'album:blue', 'genre:jazz'],
                meaning: $localize`The artist or the album's artist, the album and the genre that the tags of an \
audio file name.`,
            },
            {
                examples: ['year:1994', 'year:<2000', 'year:1990..1999'],
                meaning: $localize`The year that the music of an audio file was released: a year, before or after a \
year, or between two years.`,
            },
        ],
    },
    {
        title: $localize`Tags and descriptions`,
        rows: [
            {
                examples: ['t:beach', 't:"two words"'],
                meaning: $localize`Files with this tag, or with a tag inheriting from it; typing t: suggests tags.`,
            },
            { examples: ['special:untagged'], meaning: $localize`Files without tags.` },
            {
                examples: ['desc:beach', 'desc:"by the sea"', 'desc:yes'],
                meaning: $localize`Files whose description contains these words, or files that have a description. \
desc:no finds the files without one. A file has one description, which is the same for everyone in this space.`,
            },
        ],
    },
    {
        title: $localize`My favourites, ratings, and what I watched or read`,
        rows: [
            {
                examples: ['fav:yes'],
                meaning: $localize`The files in My favourites, which are yours alone. The built-in tag Favorite is \
another thing: everyone in this space shares it, and t:Favorite finds its files.`,
            },
            {
                examples: ['rating:4', 'rating:>=4', 'rating:none'],
                meaning: $localize`Files rated 4 stars, at least 4 stars, or not rated. A file has one rating, \
which is the same for everyone in this space.`,
            },
            {
                examples: ['watched:yes', 'watched:no type:video'],
                meaning: $localize`Files that you watched to the end, or videos that you haven't watched yet. \
Each account keeps its own.`,
            },
            {
                examples: ['read:yes', 'read:no e:pdf'],
                meaning: $localize`Documents that you read to the end, or PDFs that you haven't read yet. \
read: is another name for watched:, so both terms find the videos, audio files and documents that you finished.`,
            },
        ],
    },
    {
        title: $localize`Library health`,
        rows: [
            { examples: ['health:temp'], meaning: $localize`Temporary and junk files, such as .tmp files.` },
            {
                examples: ['health:broken'],
                meaning: $localize`Photos, videos and audio files that a scan couldn't read.`,
            },
            { examples: ['health:badext'], meaning: $localize`Files whose content doesn't match their extension.` },
            { examples: ['health:name'], meaning: $localize`Names that Windows or other systems refuse.` },
            { examples: ['s:=0'], meaning: $localize`Empty files.` },
        ],
    },
    {
        title: $localize`Leaving out`,
        rows: [
            {
                examples: ['-t:work', '-e:jpg', '-s:>1gb', '-w:1920'],
                meaning: $localize`A - before any term finds the files it doesn’t.`,
            },
        ],
    },
];

/**
 * "Search syntax": the query language by theme. A dialog rather than a popover, since it outgrew one; each example is
 * a button adding it to the search box (`use`).
 */
@Component({
    selector: 'sfe-search-help',
    imports: [SheetComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './search-help.dialog.html',
})
export class SearchHelpDialog {
    private readonly config = inject(ConfigService);

    /** An example picked: the term to add to the search. */
    readonly use = output<string>();

    private readonly sheet = viewChild.required<SheetComponent>('sheet');

    protected readonly sections = SEARCH_SYNTAX;

    protected readonly managesFiles = computed(
        () =>
            this.config.can(Rights.createFolders) ||
            this.config.can(Rights.renameFiles) ||
            this.config.can(Rights.deleteFiles),
    );

    constructor() {
        registerDialog((dialogs) => dialogs.searchHelp, this);
    }

    open(): void {
        this.sheet().open();
        this.sheet().scrollToTop();
    }

    protected pick(example: string): void {
        this.sheet().close();
        this.use.emit(example);
    }
}
