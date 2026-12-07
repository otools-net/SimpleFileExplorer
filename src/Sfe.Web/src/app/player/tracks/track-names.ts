/** ISO 639-2 bibliographic codes that files use, and the terminology codes that `Intl.DisplayNames` knows. */
const TERMINOLOGY: Record<string, string> = {
    alb: 'sqi',
    arm: 'hye',
    baq: 'eus',
    bur: 'mya',
    chi: 'zho',
    cze: 'ces',
    dut: 'nld',
    fre: 'fra',
    geo: 'kat',
    ger: 'deu',
    gre: 'ell',
    ice: 'isl',
    mac: 'mkd',
    mao: 'mri',
    may: 'msa',
    per: 'fas',
    rum: 'ron',
    slo: 'slk',
    tib: 'bod',
    wel: 'cym',
};

let names: Intl.DisplayNames | null | undefined;

/** The name of a language code of a video's track (`eng`, `fre`, `pt-BR`) in the browser's language; else the code. */
export function languageName(code: string | null): string | null {
    if (!code) return null;
    names ??= typeof Intl.DisplayNames === 'function' ? new Intl.DisplayNames(undefined, { type: 'language' }) : null;
    try {
        const name = names?.of(TERMINOLOGY[code] ?? code);
        return name && name !== code ? name : code;
    } catch {
        // Not a code the browser knows ("qaa", a typo in the file).
        return code;
    }
}
