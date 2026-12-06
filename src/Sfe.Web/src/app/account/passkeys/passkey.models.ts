/** A passkey of the account, as My account lists it (`GET me/passkeys`). */
export interface PasskeyInfo {
    id: number;
    name: string;
    created: string;
    lastUsed: string | null;
}

/** The account's passkeys, and whether passkeys work at this address. */
export interface OwnPasskeys {
    passkeys: PasskeyInfo[];
    /** Why passkeys can't be added or used here (the server's sentence); null when they can. */
    problem: string | null;
    /** The address passkeys work at (`https://example.com/`); null with a problem. */
    origin: string | null;
    /** The account also has an authenticator app's code as its second step. */
    code: boolean;
}

/** A credential the browser may use, in the server's options. */
export interface PasskeyDescriptor {
    type: string;
    id: string;
    transports: string[] | null;
}

/** What `navigator.credentials.create()` needs, as the server writes it (bytes in base64url). */
export interface PasskeyCreationOptions {
    rp: { id: string; name: string };
    user: { id: string; name: string; displayName: string };
    challenge: string;
    pubKeyCredParams: { type: string; alg: number }[];
    timeout: number;
    excludeCredentials: PasskeyDescriptor[];
    authenticatorSelection: { residentKey: string; requireResidentKey: boolean; userVerification: string };
    attestation: string;
}

/** What `navigator.credentials.get()` needs, as the server writes it (bytes in base64url). */
export interface PasskeyRequestOptions {
    challenge: string;
    rpId: string;
    timeout: number;
    allowCredentials: PasskeyDescriptor[];
    userVerification: string;
}

/** The browser's answer, as `PublicKeyCredential.toJSON()` writes it. */
export interface PasskeyCredentialJson {
    id: string;
    rawId: string;
    type: 'public-key';
    response: {
        clientDataJSON: string;
        attestationObject?: string;
        transports?: string[];
        authenticatorData?: string;
        signature?: string;
        userHandle?: string | null;
    };
}
