// The one function of the `qrcode` package SFE uses (account/second-step.component.ts): its own types package would
// bring Node's into the app (timers typed as Node's).
declare module 'qrcode' {
    type ToDataUrl = (
        text: string,
        options?: { margin?: number; width?: number; errorCorrectionLevel?: 'L' | 'M' | 'Q' | 'H' },
    ) => Promise<string>;
    export const toDataURL: ToDataUrl | undefined;
    const qrcode: { toDataURL: ToDataUrl };
    export default qrcode;
}
