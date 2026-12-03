import { ConflictChoice } from '../file.models';

export type UploadState =
    'asking' | 'queued' | 'uploading' | 'paused' | 'done' | 'skipped' | 'failed' | 'cancelled' | 'interrupted';

/** A file to upload, picked or dropped: its name is a path below the folder for a folder upload. */
export interface PickedFile {
    file: File;
    name: string;
}

/** One file of an upload batch. */
export interface UploadItem {
    key: number;
    /** Null for an upload interrupted by a reload, until the file is picked or dropped again. */
    file: File | null;
    name: string;
    size: number;
    modified: number | null;
    id: string | null;
    sent: number;
    state: UploadState;
    /** The name is taken there (from the check, or at the finish). */
    exists: boolean;
    /** The answer about the name taken. */
    choice: ConflictChoice;
    message: string | null;
    tries: number;
}

/** Files uploaded together into a folder. */
export interface UploadBatch {
    key: number;
    target: string;
    /** The connection it goes to, kept while the person goes elsewhere; null: the library (see `uploadConnection`). */
    connection: number | null;
    items: UploadItem[];
    /** The session may replace files there (they go to the trash). */
    canReplace: boolean;
    started: number;
    /** Bytes sent in this page, for the speed. */
    sentHere: number;
}
