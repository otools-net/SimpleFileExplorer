import type { LibraryItem } from '../core/models/models';
import type { TagSummary } from '../core/models/tag.models';
import type { DuplicateSummary, SimilarVideoState } from '../core/models/task.models';

export interface DuplicateGroup {
    size: number;
    fingerprint: string;
    count: number;
    wastedBytes: number;
    files: LibraryItem[];
}

export interface DuplicateResults {
    path: string;
    groups: DuplicateGroup[];
    hasMore: boolean;
    next: string | null;
    summary: DuplicateSummary | null;
    fingerprinting: boolean;
    minimumSize: number;
    canRemove: boolean;
    /** A copy removed is deleted for good, not moved to the trash (`Files:DeletePermanently`). */
    removesPermanently?: boolean;
}

export interface SimilarVideoResults {
    path: string;
    status: {
        state: SimilarVideoState;
        checked: number;
        total: number;
        started: string | null;
        finished: string | null;
        message: string | null;
    };
    summary: {
        groups: number;
        files: number;
        wastedBytes: number;
        videos: number;
        compared: number;
        minimumPercent: number;
    } | null;
    groups: {
        count: number;
        wastedBytes: number;
        videos: { file: LibraryItem; match: number | null; duration: number }[];
    }[];
    hasMore: boolean;
    next: string | null;
    trickplayEnabled: boolean;
}

export interface SimilarPicture {
    file: LibraryItem;
    match: number | null;
    width: number | null;
    height: number | null;
}

export interface SimilarPictureGroup {
    count: number;
    wastedBytes: number;
    pictures: SimilarPicture[];
}

export interface SimilarPictureResults {
    path: string;
    status: SimilarVideoResults['status'];
    summary: {
        groups: number;
        files: number;
        wastedBytes: number;
        compared: number;
        /** Pictures not hashed yet when the comparison ran. */
        waiting: number;
        minimumPercent: number;
    } | null;
    groups: SimilarPictureGroup[];
    hasMore: boolean;
    next: string | null;
    /** Thumbnails are on and ffmpeg is found: pictures get their hashes. */
    thumbnailsAvailable: boolean;
    canRemove: boolean;
    /** A picture removed is deleted for good, not moved to the trash (`Files:DeletePermanently`). */
    removesPermanently: boolean;
}

export interface MissingFileInfo {
    id: number;
    path: string;
    name: string;
    size: number;
    modified: string;
    missingSince: string;
    tags: TagSummary[];
    candidates: LibraryItem[];
}

export interface MissingFileResults {
    items: MissingFileInfo[];
    total: number | null;
    hasMore: boolean;
    next: number | null;
    enabled: boolean;
}
