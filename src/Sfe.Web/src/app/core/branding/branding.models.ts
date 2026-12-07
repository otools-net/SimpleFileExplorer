/** A theme's shade of the accent colour (`AccentShade` of the API). */
export interface AccentShade {
    /** `#rrggbb`. */
    color: string;
    /** The text written on the accent: black or white. */
    textColor: string;
    /** The contrast with the theme's surface (3 at least). */
    ratio: number;
    /** The colour chosen didn't stand out enough on this theme: a lighter or darker shade of it. */
    adjusted: boolean;
}

/** The accent colour chosen and each theme's shade (`AccentShades` of the API). */
export interface AccentShades {
    chosen: string;
    dark: AccentShade;
    light: AccentShade;
}

/** How the server presents itself (`GET api/v1/branding`, agents/docs/features/branding.md). */
export interface BrandingView {
    /** In place of "SFE"; null for SFE's own. */
    name: string | null;
    accent: AccentShades | null;
    /** Links relative to the app's address, with their version; null without a picture. */
    logo: string | null;
    background: string | null;
}

/** The pictures an administrator gives the server, as the routes name them. */
export type BrandingPicture = 'logo' | 'background';
