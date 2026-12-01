// The code an authenticator app shows (RFC 6238: HMAC-SHA1, 6 digits, 30 s), for the specs of the second step.
import { createHmac } from 'node:crypto';

const ALPHABET = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567';

function base32(text: string): Buffer {
    let bits = 0;
    let value = 0;
    const bytes: number[] = [];
    for (const character of text.replace(/[\s=-]/g, '').toUpperCase()) {
        value = (value << 5) | ALPHABET.indexOf(character);
        bits += 5;
        if (bits >= 8) {
            bytes.push((value >>> (bits - 8)) & 0xff);
            bits -= 8;
        }
    }
    return Buffer.from(bytes);
}

/** The code of `secret` (base 32, as SFE shows it) at `when`, `offset` steps away. */
export function totp(secret: string, when = Date.now(), offset = 0): string {
    const counter = Buffer.alloc(8);
    counter.writeBigInt64BE(BigInt(Math.floor(when / 30_000) + offset));
    const hash = createHmac('sha1', base32(secret)).update(counter).digest();
    const start = hash[hash.length - 1] & 0x0f;
    return String((hash.readUInt32BE(start) & 0x7fffffff) % 1_000_000).padStart(6, '0');
}
