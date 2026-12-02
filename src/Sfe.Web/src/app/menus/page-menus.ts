import { MenuTarget } from './menu-target';

/** The menu of a link: open it (as a click on it does), in a new tab, or copy its address (`copyLink`). */
export function linkMenu(link: HTMLAnchorElement, copyLink: (href: string) => void): MenuTarget {
    const href = link.href;
    return {
        kind: 'appLink',
        key: `link:${href}`,
        name: link.textContent?.trim() || link.getAttribute('aria-label') || href,
        entries: () => [
            {
                id: 'open',
                label: $localize`Open`,
                icon: 'right',
                title: $localize`Follow this link.`,
                run: () => link.click(),
            },
            {
                id: 'newTab',
                label: $localize`Open in new tab`,
                icon: 'external',
                title: $localize`Follow this link in a tab of its own.`,
                href,
                newTab: true,
            },
            {
                id: 'copyLink',
                label: $localize`Copy link address`,
                icon: 'copy',
                title: $localize`Copy where this link goes.`,
                run: () => copyLink(href),
            },
        ],
    };
}

/** A page's own menu, for pages with nothing else to offer (the administration): back, reload, its address. */
export function pageMenu(name: string, copyLink: (href: string) => void): MenuTarget {
    return {
        kind: 'page',
        key: `page:${name}`,
        name,
        entries: () => [
            {
                id: 'back',
                label: $localize`Back`,
                icon: 'left',
                title: $localize`Go back to the page before this one.`,
                run: () => history.back(),
            },
            {
                id: 'reload',
                label: $localize`Reload`,
                icon: 'refresh',
                title: $localize`Load this page again.`,
                run: () => location.reload(),
            },
            {
                id: 'newTab',
                label: $localize`Open in new tab`,
                icon: 'external',
                title: $localize`Open this page in a tab of its own.`,
                href: location.href,
                newTab: true,
            },
            {
                id: 'copyLink',
                label: $localize`Copy page link`,
                icon: 'copy',
                title: $localize`Copy the address of this page.`,
                run: () => copyLink(location.href),
            },
        ],
    };
}
