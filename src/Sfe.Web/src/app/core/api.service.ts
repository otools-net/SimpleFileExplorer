import { Injectable } from '@angular/core';
import { AccessRoutes } from './api-access';
import { withQuery } from './api-query';
import { BrowseAsk } from '../library/library.models';
import { FolderPicker } from './models';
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
} from './connection.models';

export { ApiError, redirected } from './api-error';
export { API_BASE, TAB_ID } from './api-requests';
export { editingSession } from './editing-session';

/**
 * The JSON API of the server. Routes are written below `API_BASE` (`config` is `api/v1/config`), relative, so the app
 * also works under a virtual directory. Requests resolve with the body; `signal` (AbortSignal) cancels a request, and
 * the work on the server, e.g. when the user navigates on. A 409 (conflict) resolves with its body: the API answers
 * with the current state then.
 */
@Injectable({ providedIn: 'root' })
export class Api extends AccessRoutes {
    /** Connections to other storage (agents/docs/features/connections.md); `kind` of a provider (`dropbox`). */
    connections = () => this.get<ConnectionsView>('connections');
    /** A page of a connection's folder (`path` relative to its root); a 409 rejects (`getOrRefused`). */
    connectionBrowse = (id: number, query: BrowseAsk, signal?: AbortSignal) =>
        this.getOrRefused<ConnectionListing>(`connections/${id}/browse`, query, signal);
    updateConnection = (id: number, change: ConnectionChange) =>
        this.patch<ConnectionInfo>(`connections/${id}`, change);
    removeConnection = (id: number) => this.delete<void>(`connections/${id}`);
    setConnectionLibraries = (id: number, allLibraries: boolean, libraryIds: number[]) =>
        this.put<ConnectionInfo>(`connections/${id}/libraries`, { allLibraries, libraryIds });
    setConnectionGroups = (id: number, groups: Record<number, FolderLevelName>) =>
        this.put<ConnectionInfo>(`connections/${id}/groups`, { groups });
    /** The library's folder rules in a connection; setting them replaces them all. Its sub-folders, for the picker. */
    connectionRules = (id: number) => this.get<ConnectionRuleView[]>(`connections/${id}/folder-rules`);
    setConnectionRules = (id: number, rules: ConnectionRule[]) =>
        this.put<ConnectionRuleView[]>(`connections/${id}/folder-rules`, { rules });
    connectionFolders = (id: number, path: string) =>
        this.getOrRefused<FolderPicker>(`connections/${id}/folders`, { path });
    connectionIndex = (id: number) => this.get<ConnectionIndexStatus>(`connections/${id}/index`);
    syncConnectionIndex = (id: number) => this.post<ConnectionIndexStatus>(`connections/${id}/index/sync`);
    authorizeConnection = (request: ConnectRequest, validateOnly?: true) =>
        this.post<SignInBegun>(withQuery('connections/authorize', { validateOnly }), request);
    reauthorizeConnection = (id: number, method: SignInKindName, fields: Record<string, string> = {}) =>
        this.post<SignInBegun>(`connections/${id}/reauthorize`, { method, fields });
    completeConnection = (state: string, fields: Record<string, string>) =>
        this.post<SignInDone>('connections/authorize/complete', { state, fields });
    connectionProviders = () => this.get<ProviderSetup[]>('connections/providers');
    setProviderSecret = (kind: string, secret: string) =>
        this.put<void>(`connections/providers/${kind}/secret`, { secret });
    removeProviderSecret = (kind: string) => this.delete<void>(`connections/providers/${kind}/secret`);
    testProvider = (kind: string) => this.post<ProviderTest>(`connections/providers/${kind}/test`);
}
