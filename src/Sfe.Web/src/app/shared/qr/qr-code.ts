/**
 * A QR code of `text` as a PNG data address, drawn here (no external service) by the `qrcode` package (MIT), which
 * is loaded when first needed: it stays out of the first download. Error correction level M, a margin of 2 modules.
 */
export async function qrCodeImage(text: string, width: number): Promise<string> {
    // A CommonJS package: bundled, its functions may sit under `default`.
    const loaded = await import('qrcode');
    const toDataURL = loaded.toDataURL ?? loaded.default.toDataURL;
    return toDataURL(text, { margin: 2, width, errorCorrectionLevel: 'M' });
}
