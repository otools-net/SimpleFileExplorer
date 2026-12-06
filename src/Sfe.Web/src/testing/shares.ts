import { PublicShareInfo } from '../app/sharing/share.models';

/** A public share as the owner's routes give it: a working link to a folder, until the end of 2026. */
export function share(overrides: Partial<PublicShareInfo> = {}): PublicShareInfo {
    return {
        id: 7,
        tenantId: 1,
        userId: 1,
        owner: 'admin',
        kind: 'folder',
        path: 'Media/Holidays',
        itemCount: 0,
        label: null,
        hasPassword: false,
        allowDownload: true,
        showSubfolders: true,
        downloadLimit: null,
        downloadCount: 0,
        openCount: 0,
        lastOpened: null,
        created: '2026-12-01T10:00:00Z',
        expires: '2026-12-31T10:00:00Z',
        ended: null,
        endReason: null,
        status: 'working',
        link: 'share#abc',
        ...overrides,
    };
}
