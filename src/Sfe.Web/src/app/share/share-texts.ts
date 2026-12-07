import { icu } from '../core/i18n/icu';

/** The texts of the page that people without an account see when they open a share link. */
export const shareTexts = {
    /** The page's title in the browser's tab, before the share is known. */
    pageTitle: (): string => $localize`:title of the page of a share link:Shared files`,
    goneHeading: (): string => $localize`Nothing to show at this link`,
    goneText: (): string =>
        $localize`This link may have ended, or its owner may have stopped sharing it. Ask the person who sent you the \
link for a new one.`,
    busyHeading: (): string => $localize`Too many tries`,
    busyText: (): string =>
        $localize`Too many wrong links or passwords came from your network. Wait a few minutes, then try again.`,
    errorHeading: (): string => $localize`The shared files can't be shown`,
    errorText: (): string =>
        $localize`The server didn't answer as expected. Check your connection, then try again in a moment.`,
    passwordHeading: (): string => $localize`This link needs a password`,
    passwordText: (): string => $localize`Type the password that the person who shared the files gave you.`,
    passwordAgain: (): string =>
        $localize`The link was open for a long time, so it needs its password again. Type the password to go on.`,
    wrongPassword: (): string => $localize`The password is wrong. Check it and try again.`,
    viewOnly: (): string => $localize`You can view these files, but the owner of this link doesn't allow downloads.`,
    noDownloadsLeft: (): string =>
        $localize`You can still view these files, but this link allows no more downloads, because its owner set a \
limit and it has been reached.`,
    downloadsLeft: (count: number): string =>
        icu(
            $localize`{count, plural, one {This link allows # more download.} other {This link allows # more \
downloads.}}`,
            { count },
        ),
    expires: (date: string): string => $localize`This link works until ${date}:date:.`,
    emptyFolder: (): string => $localize`This folder is empty`,
    /** A link to a collection that gives no file now. */
    emptyCollection: (): string => $localize`This collection has no files to show`,
    /** The files of a page, beside its folders. */
    files: (): string => $localize`:heading of the files of a shared folder:Files`,
    folders: (): string => $localize`:heading of the folders of a shared folder:Folders`,
    noPreview: (): string => $localize`This file can't be shown here.`,
    noPreviewDownload: (): string => $localize`This file can't be shown here. Download it to open it on your device.`,
    cannotPlay: (): string => $localize`This browser can't play this file.`,
    /** A folder's hint in the listing. */
    openFolder: (name: string): string => $localize`Open the folder “${name}:name:”.`,
    openFile: (name: string): string => $localize`Show “${name}:name:”.`,
    download: (name: string): string => $localize`Download “${name}:name:” to your device.`,
    downloadAllHint: (): string => $localize`Download all the shared files as one zip file.`,
    downloadFolderHint: (): string => $localize`Download the files of this folder as one zip file.`,
};
