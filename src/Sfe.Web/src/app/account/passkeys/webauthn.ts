import type {
    PasskeyCreationOptions,
    PasskeyCredentialJson,
    PasskeyDescriptor,
    PasskeyRequestOptions,
} from './passkey.models';

/**
 * The browser's side of passkeys (WebAuthn): the server's options, written as JSON with base64url bytes, turned into
 * what `navigator.credentials.create()` and `.get()` take, and their answer turned back into JSON. Written by hand
 * rather than with `PublicKeyCredential.parse…FromJSON()`, which older browsers lack. Only the sign-in page and
 * My account import it (both lazy).
 */

/** Whether this page can use passkeys: a secure page (https, or localhost) in a browser that has them. */
export function passkeysSupported(): boolean {
    return (
        typeof window !== 'undefined' &&
        window.isSecureContext &&
        typeof window.PublicKeyCredential === 'function' &&
        !!navigator.credentials
    );
}

/** Asks the browser to make a passkey with the server's options; its answer, to send back. */
export async function createPasskey(options: PasskeyCreationOptions): Promise<PasskeyCredentialJson> {
    const publicKey: PublicKeyCredentialCreationOptions = {
        rp: options.rp,
        user: { ...options.user, id: bytes(options.user.id) },
        challenge: bytes(options.challenge),
        pubKeyCredParams: options.pubKeyCredParams.map((p) => ({ type: 'public-key', alg: p.alg })),
        timeout: options.timeout,
        excludeCredentials: options.excludeCredentials.map(descriptor),
        authenticatorSelection: {
            residentKey: options.authenticatorSelection.residentKey as ResidentKeyRequirement,
            requireResidentKey: options.authenticatorSelection.requireResidentKey,
            userVerification: options.authenticatorSelection.userVerification as UserVerificationRequirement,
        },
        attestation: 'none',
    };
    const credential = (await navigator.credentials.create({ publicKey })) as PublicKeyCredential | null;
    if (!credential) throw new DOMException('No passkey was made.', 'NotAllowedError');
    const response = credential.response as AuthenticatorAttestationResponse;
    return {
        id: credential.id,
        rawId: text(credential.rawId),
        type: 'public-key',
        response: {
            clientDataJSON: text(response.clientDataJSON),
            attestationObject: text(response.attestationObject),
            transports: response.getTransports?.() ?? [],
        },
    };
}

/** Asks the browser to sign the server's challenge with a passkey; its answer, to send back. */
export async function getPasskey(options: PasskeyRequestOptions): Promise<PasskeyCredentialJson> {
    const publicKey: PublicKeyCredentialRequestOptions = {
        challenge: bytes(options.challenge),
        rpId: options.rpId,
        timeout: options.timeout,
        allowCredentials: options.allowCredentials.map(descriptor),
        userVerification: options.userVerification as UserVerificationRequirement,
    };
    const credential = (await navigator.credentials.get({ publicKey })) as PublicKeyCredential | null;
    if (!credential) throw new DOMException('No passkey was chosen.', 'NotAllowedError');
    const response = credential.response as AuthenticatorAssertionResponse;
    return {
        id: credential.id,
        rawId: text(credential.rawId),
        type: 'public-key',
        response: {
            clientDataJSON: text(response.clientDataJSON),
            authenticatorData: text(response.authenticatorData),
            signature: text(response.signature),
            userHandle: response.userHandle ? text(response.userHandle) : null,
        },
    };
}

/**
 * What to tell the person when the browser's side failed: cancelled or timed out, already saved, refused at this
 * address; null when the error came from the server (its own message is shown).
 */
export function passkeyBrowserError(error: unknown): string | null {
    if (!(error instanceof DOMException)) return null;
    switch (error.name) {
        case 'NotAllowedError':
        case 'AbortError':
            return $localize`The passkey request was cancelled, or it took too long. Try again.`;
        case 'InvalidStateError':
            return $localize`This device or security key already has a passkey for your account.`;
        case 'SecurityError':
            return $localize`The browser refused passkeys at this address. Open SFE at the address that your \
administrator set for it.`;
        default:
            return $localize`The browser could not use a passkey: ${error.message}:reason:`;
    }
}

function descriptor(credential: PasskeyDescriptor): PublicKeyCredentialDescriptor {
    return {
        type: 'public-key',
        id: bytes(credential.id),
        transports: (credential.transports ?? undefined) as AuthenticatorTransport[] | undefined,
    };
}

/** Base64url (without padding) to bytes. */
export function bytes(base64url: string): ArrayBuffer {
    const base64 = base64url.replace(/-/g, '+').replace(/_/g, '/');
    const binary = atob(base64 + '='.repeat((4 - (base64.length % 4)) % 4));
    const result = new Uint8Array(binary.length);
    for (let i = 0; i < binary.length; i++) result[i] = binary.charCodeAt(i);
    return result.buffer;
}

/** Bytes to base64url (without padding). */
export function text(buffer: ArrayBuffer): string {
    let binary = '';
    for (const byte of new Uint8Array(buffer)) binary += String.fromCharCode(byte);
    return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}
