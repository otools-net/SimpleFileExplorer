import { Injectable } from '@angular/core';
import { AccessRoutes } from './api-access';
import { withQuery } from './api-query';
import { BrowseAsk } from '../../library/library.models';
import { FolderPicker } from '../models/models';
import {
    ConnectionChange,
    ConnectionIndexStatus,
    ConnectionInfo,
    ConnectionListing,
    ConnectionRule,
    ConnectionRuleView,
    ConnectionsView,
    ConnectRequest,
    FolderLevelName,
    ProviderSetup,
    ProviderTest,
    SignInBegun,
    SignInDone,
    SignInKindName,
} from '../models/connection.models';

export { ApiError, redirected } from './api-error';
export { API_BASE, TAB_ID } from './api-requests';
export { editingSession } from '../editing-session';

/**
 * The JSON API of the server. Routes are written below `API_BASE` (`config` is `api/v1/config`), relative, so the app
 * also works under a virtual directory. Requests resolve with the body; `signal` (AbortSignal) cancels a request, and
 * the work on the server, e.g. when the user navigates on. A 409 (conflict) resolves with its body: the API answers
 * with the current state then.
 */
@Injectable({ providedIn: 'root' })
export class Api extends AccessRoutes {
    /** Connections to other storage (agents/docs/features/connections.md); `kind` of a provider (`dropbox`). */
    readonly connections = () => this.get<ConnectionsView>('connections');
    /** A page of a connection's folder (`path` relative to its root); a 409 rejects (`getOrRefused`). */
    readonly connectionBrowse = (id: number, query: BrowseAsk, signal?: AbortSignal) =>
        this.getOrRefused<ConnectionListing>(`connections/${id}/browse`, query, signal);
    readonly updateConnection = (id: number, change: ConnectionChange) =>
        this.patch<ConnectionInfo>(`connections/${id}`, change);
    readonly removeConnection = (id: number) => this.delete<void>(`connections/${id}`);
    readonly setConnectionLibraries = (id: number, allLibraries: boolean, libraryIds: number[]) =>
        this.put<ConnectionInfo>(`connections/${id}/libraries`, { allLibraries, libraryIds });
    readonly setConnectionGroups = (id: number, groups: Record<number, FolderLevelName>) =>
        this.put<ConnectionInfo>(`connections/${id}/groups`, { groups });
    /** The library's folder rules in a connection; setting them replaces them all. Its sub-folders, for the picker. */
    readonly connectionRules = (id: number) => this.get<ConnectionRuleView[]>(`connections/${id}/folder-rules`);
    readonly setConnectionRules = (id: number, rules: ConnectionRule[]) =>
        this.put<ConnectionRuleView[]>(`connections/${id}/folder-rules`, { rules });
    readonly connectionFolders = (id: number, path: string) =>
        this.getOrRefused<FolderPicker>(`connections/${id}/folders`, { path });
    readonly connectionIndex = (id: number) => this.get<ConnectionIndexStatus>(`connections/${id}/index`);
    readonly syncConnectionIndex = (id: number) => this.post<ConnectionIndexStatus>(`connections/${id}/index/sync`);
    readonly authorizeConnection = (request: ConnectRequest, validateOnly?: true) =>
        this.post<SignInBegun>(withQuery('connections/authorize', { validateOnly }), request);
    readonly reauthorizeConnection = (id: number, method: SignInKindName, fields: Record<string, string> = {}) =>
        this.post<SignInBegun>(`connections/${id}/reauthorize`, { method, fields });
    readonly completeConnection = (state: string, fields: Record<string, string>) =>
        this.post<SignInDone>('connections/authorize/complete', { state, fields });
    readonly connectionProviders = () => this.get<ProviderSetup[]>('connections/providers');
    readonly setProviderSecret = (kind: string, secret: string) =>
        this.put<void>(`connections/providers/${kind}/secret`, { secret });
    readonly removeProviderSecret = (kind: string) => this.delete<void>(`connections/providers/${kind}/secret`);
    readonly testProvider = (kind: string) => this.post<ProviderTest>(`connections/providers/${kind}/test`);
}
