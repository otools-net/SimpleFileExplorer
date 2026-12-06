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
}

/** What the fields are checked against: the space's rules, the link changed (if any), how many items it gives. */
export interface ShareFormContext {
    rules: SharesConfig;
    editing: PublicShareInfo | null;
    items: number;
    now: Date;
}

/** The fields of a new link: 30 days or the space's longest life, downloads allowed, folders shown. */
export function newForm(expiry: ExpiryChoice, label = ''): ShareForm {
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
    if (form.limitDownloads && (!Number.isInteger(form.downloadLimit) || form.downloadLimit < 1))
        return $localize`The download limit must be 1 or more.`;
    return null;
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
    if (form.limitDownloads) update.downloadLimit = form.downloadLimit;
    else update.noDownloadLimit = true;
    return update;
}
