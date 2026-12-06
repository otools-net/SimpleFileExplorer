import { icu } from '../core/i18n/icu';
import { dateProblem, ExpiryChoice, expiryOf } from './share-expiry';
import { PublicShareInfo, SharesConfig, ShareOptionsInput, ShareUpdateInput } from './share.models';

/** The longest title of a link (`PublicShare.MaxLabelLength` on the server). */
export const MAX_LABEL = 200;

/** The shortest password of a link (`PublicShareRules.MinPasswordLength`). */
export const MIN_PASSWORD = 8;

/** The share dialog's fields. */
export interface ShareForm {
    label: string;
    expiry: ExpiryChoice;
    /** The date chosen (`yyyy-mm-dd`) when `expiry` is `date`. */
    date: string;
    /** A new password; empty: none for a new link, the same one for a link changed. */
    password: string;
    removePassword: boolean;
    allowDownload: boolean;
    showSubfolders: boolean;
    limitDownloads: boolean;
    downloadLimit: number;
    newAddress: boolean;
    /** Guests only send files into the folder (a link that receives files). */
    uploadOnly: boolean;
    /** With `uploadOnly`: the most guests may send in all, in megabytes. */
    dropMegabytes: number;
    limitFileSize: boolean;
    /** With `limitFileSize`: the largest file, in megabytes. */
    fileMegabytes: number;
}

/** Bytes in a megabyte, as the server counts them. */
export const MEGABYTE = 1024 * 1024;

/** The total proposed for a link that receives files: 1 GB, or the space's maximum when it is smaller. */
export function proposedDrop(maxDropMegabytes: number | undefined): number {
    return maxDropMegabytes ? Math.min(1024, maxDropMegabytes) : 1024;
}

/** What the fields are checked against: the space's rules, the link changed (if any), how many items it gives. */
export interface ShareFormContext {
    rules: SharesConfig;
    editing: PublicShareInfo | null;
    items: number;
    now: Date;
}

/** The fields of a new link: 30 days or the space's longest life, downloads allowed, folders shown. */
export function newForm(expiry: ExpiryChoice, label = '', maxDropMegabytes?: number): ShareForm {
    return {
        label,
        expiry,
        date: '',
        password: '',
        removePassword: false,
        allowDownload: true,
        showSubfolders: true,
        limitDownloads: false,
        downloadLimit: 10,
        newAddress: false,
        uploadOnly: false,
        dropMegabytes: proposedDrop(maxDropMegabytes),
        limitFileSize: false,
        fileMegabytes: 100,
    };
}

/** The fields of a link changed: its own values, its end kept. */
export function formOf(share: PublicShareInfo): ShareForm {
    return {
        ...newForm('keep', share.label ?? ''),
        allowDownload: share.allowDownload,
        showSubfolders: share.showSubfolders,
        limitDownloads: share.downloadLimit !== null,
        downloadLimit: share.downloadLimit ?? 10,
        uploadOnly: share.kind === 'drop',
        dropMegabytes: share.dropLimit ? Math.max(1, Math.round(share.dropLimit / MEGABYTE)) : 1024,
        limitFileSize: Boolean(share.dropFileLimit),
        fileMegabytes: share.dropFileLimit ? Math.max(1, Math.round(share.dropFileLimit / MEGABYTE)) : 100,
    };
}

/** Why the link can't be made or changed with these fields; null when it can. */
export function formProblem(form: ShareForm, context: ShareFormContext): string | null {
    const { rules, editing } = context;
    if (form.label.trim().length > MAX_LABEL)
        return $localize`The title can have at most ${MAX_LABEL}:count: characters.`;
    if (!editing && context.items > rules.maxItems)
        return icu(
            $localize`{max, plural, one {A link can give at most # item. Select fewer items.} \
other {A link can give at most # items. Select fewer items.}}`,
            { max: rules.maxItems },
        );
    if (form.expiry === 'date') {
        const problem = dateProblem(form.date, rules.maxDays, context.now);
        if (problem) return problem;
    }
    if (form.password && form.password.length < MIN_PASSWORD)
        return $localize`The password needs at least ${MIN_PASSWORD}:count: characters.`;
    const keepsPassword = Boolean(editing?.hasPassword) && !form.removePassword;
    if (rules.requirePassword && !form.password && !keepsPassword)
        return $localize`In this space, every link needs a password.`;
    if (form.uploadOnly) return dropProblem(form, rules);
    if (form.limitDownloads && (!Number.isInteger(form.downloadLimit) || form.downloadLimit < 1))
        return $localize`The download limit must be 1 or more.`;
    return null;
}

/** Why the sizes of a link that receives files can't be; null when they can. */
function dropProblem(form: ShareForm, rules: SharesConfig): string | null {
    const max = rules.maxDropMegabytes ?? 0;
    if (!Number.isInteger(form.dropMegabytes) || form.dropMegabytes < 1)
        return $localize`The total that the link can receive must be 1 MB or more.`;
    if (max > 0 && form.dropMegabytes > max)
        return $localize`In this space, a link can receive at most ${max}:count: MB in all.`;
    if (!form.limitFileSize) return null;
    if (!Number.isInteger(form.fileMegabytes) || form.fileMegabytes < 1)
        return $localize`The largest file must be 1 MB or more.`;
    return form.fileMegabytes > form.dropMegabytes
        ? $localize`The largest file can't be more than the total that the link can receive.`
        : null;
}

/** The options of a new link, for `POST me/shares`. */
export function inputOf(form: ShareForm, now: Date): ShareOptionsInput {
    return {
        label: form.label.trim() || null,
        expires: expiryOf(form.expiry, form.date, now) ?? null,
        password: form.password || null,
        allowDownload: form.allowDownload,
        showSubfolders: form.showSubfolders,
        downloadLimit: form.limitDownloads ? form.downloadLimit : null,
        uploadOnly: form.uploadOnly,
        dropLimit: form.uploadOnly ? form.dropMegabytes * MEGABYTE : null,
        dropFileLimit: form.uploadOnly && form.limitFileSize ? form.fileMegabytes * MEGABYTE : null,
    };
}

/** What changes of a link, for `PATCH me/shares/{id}`: every option, the end and the password only when changed. */
export function updateOf(form: ShareForm, now: Date): ShareUpdateInput {
    const update: ShareUpdateInput = {
        label: form.label.trim(),
        allowDownload: form.allowDownload,
        showSubfolders: form.showSubfolders,
        newAddress: form.newAddress,
    };
    const expires = expiryOf(form.expiry, form.date, now);
    if (expires === null) update.noExpiry = true;
    else if (expires !== undefined) update.expires = expires;
    if (form.removePassword) update.removePassword = true;
    else if (form.password) update.password = form.password;
    if (form.uploadOnly) return dropUpdate(update, form);
    if (form.limitDownloads) update.downloadLimit = form.downloadLimit;
    else update.noDownloadLimit = true;
    return update;
}

/** The sizes of a link that receives files, changed (its reading options stay off). */
function dropUpdate(update: ShareUpdateInput, form: ShareForm): ShareUpdateInput {
    update.dropLimit = form.dropMegabytes * MEGABYTE;
    if (form.limitFileSize) update.dropFileLimit = form.fileMegabytes * MEGABYTE;
    else update.noDropFileLimit = true;
    return update;
}
