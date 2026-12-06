import { Api } from '../../core/api/api.service';
import { SessionInfo } from '../../core/models/access.models';
import { getPasskey, passkeyBrowserError } from './webauthn';

/** Signs in with a passkey, without a name or password: the server's challenge, signed by the person's passkey. */
export async function passkeySession(api: Api, remember: boolean): Promise<SessionInfo> {
    const options = await api.passkeySignIn();
    return api.signInWithPasskey(await getPasskey(options), remember);
}

/** Finishes a sign-in whose password was right with one of the account's passkeys (the ticket of its answer). */
export async function passkeySecondStepSession(api: Api, ticket: string): Promise<SessionInfo> {
    const options = await api.passkeySecondStep(ticket);
    return api.completeSecondStepWithPasskey(ticket, await getPasskey(options));
}

/** What the sign-in page says when a passkey didn't sign the person in. */
export function passkeySignInError(error: unknown): string {
    return passkeyBrowserError(error) ?? (error as Error).message;
}
